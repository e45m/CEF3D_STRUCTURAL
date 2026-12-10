namespace CEF;

// Geometry, material and classification of one shell area, with its local frame as the solver builds it
// (space3d.getPlaneRotMtrxGlobToLoc): ex = edge 1-2 projected on the plane, ez = diagonal 1-3 x diagonal 2-4, ey = ez x ex.
public sealed class AreaInfo
{
    public Area A;
    public areaSection Sec;
    public Material Mat;
    public AreaAsg Asg;                 // null when the area has no assignment
    public int Kind;                    // DsgKind.Wall / DsgKind.Slab, 0 when omitted
    public string Omit = "";            // reason when omitted
    public double[] Ex = new double[3], Ey = new double[3], Ez = new double[3];
    public double[] P = new double[12]; // vertex coordinates [m]
    public double Wa, Wb;               // sides along local x and y [m], as the element stiffness uses them
    public double T, E, Nu, Fc;         // thickness [m], modulus and fc [kPa]
    public double Z;                    // mean elevation of the vertices [m]
    public double VertZ;                // |ez . Z|: 0 vertical plane, 1 horizontal plane

    public double Ks { get { return 5.0 / 6.0 * E / (2.0 * (1.0 + Nu)) * T; } }
    public double Dm { get { return E * T / (1.0 - Nu * Nu); } }
    public double Db { get { return E * T * T * T / (12.0 * (1.0 - Nu * Nu)); } }

    public static AreaInfo Build(ModelDB m, Area a, AreaAsg asg)
    {
        var ai = new AreaInfo { A = a, Asg = asg };
        areaSection sec; Material mat;
        var n = new[] { m.nodes.FindByID(a.Node1), m.nodes.FindByID(a.Node2), m.nodes.FindByID(a.Node3), m.nodes.FindByID(a.Node4) };
        if (n[3] == null || n[0] == null || n[1] == null || n[2] == null) { ai.Omit = I18n.T("The area is not a quadrilateral with four nodes."); return ai; }
        for (int k = 0; k < 4; k++) { ai.P[3 * k] = n[k].X; ai.P[3 * k + 1] = n[k].Y; ai.P[3 * k + 2] = n[k].Z; }
        ai.Z = (n[0].Z + n[1].Z + n[2].Z + n[3].Z) / 4.0;
        var rot = new double[3, 3];
        try { space3d.getPlaneRotMtrxGlobToLoc(ai.P, rot); }
        catch (Exception) { ai.Omit = I18n.T("The area is degenerate."); return ai; }
        for (int k = 0; k < 3; k++) { ai.Ex[k] = rot[0, k]; ai.Ey[k] = rot[1, k]; ai.Ez[k] = rot[2, k]; }
        ai.VertZ = Math.Abs(ai.Ez[2]);
        string why = DesignGate.ForArea(m, a, DsgKind.Wall, out sec, out mat);
        ai.Sec = sec; ai.Mat = mat;
        if (why.Length > 0) { ai.Omit = why; return ai; }
        ai.T = sec.Thickness; ai.E = mat.E; ai.Nu = mat.v; ai.Fc = DsgContext.FcMPa(mat) * 1000.0;
        ai.Wa = (Dist(ai.P, 0, 1) + Dist(ai.P, 3, 2)) / 2.0;
        ai.Wb = (Dist(ai.P, 0, 3) + Dist(ai.P, 1, 2)) / 2.0;
        if (!(ai.E > 0) || !(ai.Wa > 0) || !(ai.Wb > 0)) { ai.Omit = I18n.T("The area has no stiffness or size."); return ai; }
        int kind = asg != null ? asg.Kind : 0;
        if (kind == 1) ai.Kind = DsgKind.Wall;
        else if (kind == 2) ai.Kind = DsgKind.Slab;
        else if (ai.VertZ <= DsgCfg.Get("AreaWallTol")) ai.Kind = DsgKind.Wall;
        else if (ai.VertZ >= DsgCfg.Get("AreaSlabTol")) ai.Kind = DsgKind.Slab;
        else ai.Omit = I18n.T("The area is inclined: assign it as wall or slab.");
        return ai;
    }

    static double Dist(double[] p, int i, int j)
    {
        double dx = p[3 * j] - p[3 * i], dy = p[3 * j + 1] - p[3 * i + 1], dz = p[3 * j + 2] - p[3 * i + 2];
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }

    // Angle [rad] from the local x axis to a direction of the plane (counterclockwise about ez); the direction is projected on the plane
    public double AngleTo(double dx, double dy, double dz)
    {
        return Math.Atan2(dx * Ey[0] + dy * Ey[1] + dz * Ey[2], dx * Ex[0] + dy * Ex[1] + dz * Ex[2]);
    }

    // Wall: vertical direction of the plane. Slab: global X rotated by the assigned angle.
    public double DesignAngle()
    {
        if (Kind == DsgKind.Wall)
        {
            // vertical axis of the wall = global Z projected on the plane
            double vz = 1.0, ex = vz * Ez[2];
            return AngleTo(-ex * Ez[0], -ex * Ez[1], vz - ex * Ez[2]);
        }
        double ang = (Asg != null ? Asg.Angle : 0.0) * Math.PI / 180.0;
        return AngleTo(Math.Cos(ang), Math.Sin(ang), 0.0);
    }
}

// Resultants per unit length at one point: N11, N22, N12 [kN/m], M11, M22, M12 [kN-m/m], V13, V23 [kN/m]
public static class ShellVals
{
    public const int N11 = 0, N22 = 1, N12 = 2, M11 = 3, M22 = 4, M12 = 5, V13 = 6, V23 = 7;
    public static string[] Names { get { return new[] { "N11", "N22", "N12", "M11", "M22", "M12", "V13", "V23" }; } }

    // The same field rotated by theta [rad] (new x axis at theta from the local x, counterclockwise about the normal)
    public static double[] Rotate(double[] v, double theta)
    {
        double c = Math.Cos(theta), s = Math.Sin(theta);
        var o = new double[8];
        for (int k = 0; k < 6; k += 3)
        {
            double t11 = v[k], t22 = v[k + 1], t12 = v[k + 2];
            o[k] = c * c * t11 + s * s * t22 + 2.0 * c * s * t12;
            o[k + 1] = s * s * t11 + c * c * t22 - 2.0 * c * s * t12;
            o[k + 2] = -c * s * t11 + c * s * t22 + (c * c - s * s) * t12;
        }
        o[6] = c * v[6] + s * v[7];
        o[7] = -s * v[6] + c * v[7];
        return o;
    }
}

// Recovered resultants of one area for one load case
public sealed class AreaField
{
    public double[][] Gauss = new double[4][];   // 2x2 points (-s,-s) (s,-s) (s,s) (-s,s), s = 1/sqrt(3); null when approximate
    public double[][] Node = new double[4][];    // extrapolated to the vertices (approximate: the mean)
    public double[] Mean = new double[8];        // element mean
    public bool Approx;                          // true: mean of the nodal forces only (no variation inside the element)
}

// Resultant recovery for the Q4 Mindlin-Reissner shell (Q4PlateStiffness) without touching shell.cs.
// Two methods, selected by AreaRecovery:
//   0: from the nodal displacements of the case (they also exist for the superposition combinations "comb_*"):
//      membrane strains, curvatures and MITC4 shear at the Gauss points, then constitutive law.
//   1: element mean from the stored nodal forces K u (areaInternalForces), always available.
// Sign conventions (local axes: x edge 1-2, y edge 1-4, z normal by right hand):
//   N: tension positive. M11 = Db (kx + nu ky) with kx = d(ry)/dx, ky = -d(rx)/dy, kxy = d(ry)/dy - d(rx)/dx:
//   positive M11 / M22 = tension on the +z face (a slab with ez up: hogging, top tension; sagging is negative). V13 = ks (dw/dx + ry), V23 = ks (dw/dy - rx).
public sealed class ShellSource
{
    readonly ModelDB m;
    readonly Dictionary<long, int> disp = new Dictionary<long, int>();
    readonly Dictionary<long, int> forces = new Dictionary<long, int>();
    static readonly double[] XI = { -1, 1, 1, -1 }, ETA = { -1, -1, 1, 1 };
    static readonly double S = 1.0 / Math.Sqrt(3.0);

    static long Key(int a, int b) { return ((long)a << 32) | (uint)b; }

    public ShellSource(ModelDB model)
    {
        m = model;
        for (int i = 0; i < m.nodalDisplacements.Count; i++) disp[Key(m.nodalDisplacements[i].NodeID, m.nodalDisplacements[i].Case)] = i;
        for (int i = 0; i < m.areaInternalForces.Count; i++) forces[Key(m.areaInternalForces[i].AreaID, m.areaInternalForces[i].Case)] = i;
    }

    public bool HasForces(int areaId, int caseId) { return forces.ContainsKey(Key(areaId, caseId)); }

    // Nodal forces of the element in its local axes (kN, kN-m): Fz, Mx, My at the four nodes
    public bool NodalForces(AreaInfo ai, int caseId, out double[] fz, out double[] mx, out double[] my)
    {
        fz = null; mx = null; my = null;
        int idx;
        if (!forces.TryGetValue(Key(ai.A.ID, caseId), out idx)) return false;
        var r = m.areaInternalForces[idx];
        fz = new[] { r.Fz1, r.Fz2, r.Fz3, r.Fz4 };
        mx = new[] { r.Mx1, r.Mx2, r.Mx3, r.Mx4 };
        my = new[] { r.My1, r.My2, r.My3, r.My4 };
        return true;
    }

    // method: AreaRecovery. Returns null when the case has no results for the area.
    public AreaField Get(AreaInfo ai, int caseId, int method)
    {
        if (ai == null || ai.Kind == 0 && ai.Omit.Length > 0) return null;
        if (method == 0)
        {
            var f = FromDisplacements(ai, caseId);
            if (f != null) return f;
        }
        return FromNodalForces(ai, caseId);
    }

    AreaField FromNodalForces(AreaInfo ai, int caseId)
    {
        int idx;
        if (!forces.TryGetValue(Key(ai.A.ID, caseId), out idx)) return null;
        var r = m.areaInternalForces[idx];
        double[] Fx = { r.Fx1, r.Fx2, r.Fx3, r.Fx4 }, Fy = { r.Fy1, r.Fy2, r.Fy3, r.Fy4 }, Fz = { r.Fz1, r.Fz2, r.Fz3, r.Fz4 };
        double[] mx = { r.Mx1, r.Mx2, r.Mx3, r.Mx4 }, my = { r.My1, r.My2, r.My3, r.My4 };
        double a = ai.Wa, b = ai.Wb;
        double n11 = 0, n12 = 0, n22 = 0, m11 = 0, m12 = 0, m22 = 0, v13 = 0, v23 = 0;
        for (int k = 0; k < 4; k++)
        {
            n11 += XI[k] * Fx[k] / (2.0 * b); n12 += ETA[k] * Fx[k] / (2.0 * a); n22 += ETA[k] * Fy[k] / (2.0 * a);
            m11 += XI[k] * my[k] / (2.0 * b); m12 += ETA[k] * my[k] / (2.0 * a); m22 += -ETA[k] * mx[k] / (2.0 * a);
            v13 += XI[k] * Fz[k] / (2.0 * b); v23 += ETA[k] * Fz[k] / (2.0 * a);
        }
        var f = new AreaField { Approx = true, Mean = new[] { n11, n22, n12, m11, m22, m12, v13, v23 } };
        for (int k = 0; k < 4; k++) f.Node[k] = (double[])f.Mean.Clone();
        return f;
    }

    AreaField FromDisplacements(AreaInfo ai, int caseId)
    {
        var u = new double[24];
        int[] ids = { ai.A.Node1, ai.A.Node2, ai.A.Node3, ai.A.Node4 };
        for (int k = 0; k < 4; k++)
        {
            int di;
            if (!disp.TryGetValue(Key(ids[k], caseId), out di)) return null;
            var d = m.nodalDisplacements[di];
            double[] t = { d.dx, d.dy, d.dz }, r = { d.rx, d.ry, d.rz };
            u[6 * k + 0] = ai.Ex[0] * t[0] + ai.Ex[1] * t[1] + ai.Ex[2] * t[2];
            u[6 * k + 1] = ai.Ey[0] * t[0] + ai.Ey[1] * t[1] + ai.Ey[2] * t[2];
            u[6 * k + 2] = ai.Ez[0] * t[0] + ai.Ez[1] * t[1] + ai.Ez[2] * t[2];
            u[6 * k + 3] = ai.Ex[0] * r[0] + ai.Ex[1] * r[1] + ai.Ex[2] * r[2];
            u[6 * k + 4] = ai.Ey[0] * r[0] + ai.Ey[1] * r[1] + ai.Ey[2] * r[2];
            u[6 * k + 5] = ai.Ez[0] * r[0] + ai.Ez[1] * r[1] + ai.Ez[2] * r[2];
        }
        var f = new AreaField();
        double[] gx = { -S, S, S, -S }, gy = { -S, -S, S, S };
        for (int g = 0; g < 4; g++) f.Gauss[g] = At(ai, u, gx[g], gy[g]);
        for (int n = 0; n < 4; n++)
        {
            var v = new double[8];
            for (int g = 0; g < 4; g++)
            {
                double xs = XI[g] * Math.Sqrt(3.0) * XI[n], es = ETA[g] * Math.Sqrt(3.0) * ETA[n];
                double w = (1.0 + xs) * (1.0 + es) / 4.0;
                for (int q = 0; q < 8; q++) v[q] += w * f.Gauss[g][q];
            }
            f.Node[n] = v;
        }
        for (int q = 0; q < 8; q++) { double s = 0; for (int g = 0; g < 4; g++) s += f.Gauss[g][q]; f.Mean[q] = s / 4.0; }
        return f;
    }

    // Resultants at natural coordinates (xi, eta) from the local displacement vector u[24]
    static double[] At(AreaInfo ai, double[] u, double xi, double eta)
    {
        double a = ai.Wa, b = ai.Wb, nu = ai.Nu;
        double ex = 0, ey = 0, gxy = 0, kx = 0, ky = 0, kxy = 0;
        for (int k = 0; k < 4; k++)
        {
            double dnx = XI[k] * (1.0 + ETA[k] * eta) / (2.0 * a), dny = ETA[k] * (1.0 + XI[k] * xi) / (2.0 * b);
            double uu = u[6 * k], vv = u[6 * k + 1], rx = u[6 * k + 3], ry = u[6 * k + 4];
            ex += dnx * uu; ey += dny * vv; gxy += dny * uu + dnx * vv;
            kx += dnx * ry; ky += -dny * rx; kxy += dny * ry - dnx * rx;
        }
        double c = ai.Dm, db = ai.Db, nus = (1.0 - nu) / 2.0;
        // MITC4 transverse shear
        double gA = (u[6 * 2 + 2] - u[6 * 3 + 2]) / a + (u[6 * 2 + 4] + u[6 * 3 + 4]) / 2.0;
        double gC = (u[6 * 1 + 2] - u[6 * 0 + 2]) / a + (u[6 * 0 + 4] + u[6 * 1 + 4]) / 2.0;
        double hD = (u[6 * 2 + 2] - u[6 * 1 + 2]) / b - (u[6 * 1 + 3] + u[6 * 2 + 3]) / 2.0;
        double hB = (u[6 * 3 + 2] - u[6 * 0 + 2]) / b - (u[6 * 0 + 3] + u[6 * 3 + 3]) / 2.0;
        double gxz = (1.0 + eta) / 2.0 * gA + (1.0 - eta) / 2.0 * gC;
        double gyz = (1.0 + xi) / 2.0 * hD + (1.0 - xi) / 2.0 * hB;
        return new[]
        {
            c * (ex + nu * ey), c * (ey + nu * ex), c * nus * gxy,
            db * (kx + nu * ky), db * (ky + nu * kx), db * nus * kxy,
            ai.Ks * gxz, ai.Ks * gyz
        };
    }

    // Largest difference between the mean of the Gauss values and the mean of the nodal forces, relative to the largest value (equilibrium check)
    public double Consistency(AreaInfo ai, int caseId)
    {
        var a = FromDisplacements(ai, caseId);
        var b = FromNodalForces(ai, caseId);
        if (a == null || b == null) return double.NaN;
        double d = 0, sc = 0;
        for (int q = 0; q < 8; q++)
        {
            double scale = 0;
            for (int g = 0; g < 4; g++) scale = Math.Max(scale, Math.Abs(a.Gauss[g][q]));
            sc = Math.Max(sc, scale);
            d = Math.Max(d, Math.Abs(a.Mean[q] - b.Mean[q]));
        }
        return sc > 1e-12 ? d / sc : 0.0;
    }
}
