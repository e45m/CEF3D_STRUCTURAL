<div align="center">

# CEF3D STRUCTURAL

**Free 3D structural analysis software for Windows: frames, shells, P-delta, equivalent lateral force (NSR-10 / ASCE 7) and reinforced concrete & steel design (NSR-10 / ACI 318 / AISC 360).**

*Software de análisis y diseño estructural 3D, gratuito, para Windows. Pórticos, placas y muros (shell), P-delta, fuerza horizontal equivalente y diseño en concreto y acero.*

[![Download](https://img.shields.io/badge/Download-Windows%2010%2F11%20x64-blue)](https://github.com/e45m/CEF3D_STRUCTURAL/releases/)
[![YouTube](https://img.shields.io/badge/YouTube-CEF3D%20STRUCTURAL-red)](https://www.youtube.com/@CEF3DSTRUCTURAL)
![C#](https://img.shields.io/badge/C%23-.NET%2010-512BD4)
![Platform](https://img.shields.io/badge/platform-Windows%20x64-lightgrey)

<img width="1024" height="573" alt="CEF3D STRUCTURAL main window: 3D structural model with extruded sections" src="https://github.com/user-attachments/assets/8c7b95c5-df43-4528-a998-84d2a3b1d99a" />

</div>

---

## What is CEF3D STRUCTURAL?

CEF3D STRUCTURAL is a high-performance **3D linear structural analysis** program written natively in **C# (.NET 10, WinForms)**. It is built for civil and structural engineers who need to model buildings, frames, walls, slabs and connections, run the analysis, and review results in a friendly graphical interface.

The solver is optimized for large models, exceeding **1,000,000 degrees of freedom**, using a skyline (profile) stiffness matrix and memory-efficient sparse structures.

Keywords: structural analysis software, finite element, FEM, 3D frame analysis, shell elements, P-delta, equivalent lateral force, NSR-10, ACI 318, AISC 360, ASCE 7, reinforced concrete design, steel design, SAP2000 import, DXF export, free structural software, C#.

---

## Key features

### Analysis engine

- **Large models:** 1MM+ DOF with a skyline LDLᵗ solver (factorized once, reused for every load case).
- **Bar element:** Euler–Bernoulli 3D frame element, 12 DOF, with end releases, insertion points (offsets), section rotation, and distributed, point and thermal loads.
- **Area elements:** membrane and **Mindlin–Reissner Q4-MITC4 shell** (shear-locking free) for slabs, walls and plates.
- **Multi-freedom constraints:** rigid diaphragm, rigid plate, rigid body, weld and equal-displacement constraints (transformation method).
- **Second order:** one-step **P-delta** with consistent geometric stiffness of bars.
- **Loads:** load cases, linear-superposition combinations, multiple coordinate systems.
- **Post-processing:** bar internal forces by stations (N, Vy, Vz, Mx, My, Mz), reactions, displacements, shell forces.
- **Automatic meshing:** splits bars and areas at nodes and intersections before analysis.

### Modeling and editing tools

- Replicate, Move, Rotate, Split, Divide (by length, parts, intersections or nodes), Join bars.
- Automatic cleanup: remove orphan and overlapping nodes.
- Align and reverse local axes of bars and areas.
- Unlimited undo snapshots of the full model (100-step ring buffer).
- Unit systems: kN, N, kgf, Tonf, lbf, kip with m, cm, mm, in, ft (stored internally in kN, m, kPa).

### Visualization

- Up to **four simultaneous view frames**: 3D, XY, XZ, YZ.
- Wireframe and **extruded section** rendering, deformed shape, bar diagrams, area contours, reactions, local axes, supports and releases.
- Interface available in multiple languages (I18n).

### Databases and interoperability

- Material and section databases (`.cefdb`): AISC W shapes, European IPE / HEA / HEB / HEM, UPN, angles (L), CHS, RHS, SHS, solid circular and rectangular, steel and concrete materials for USA, Europe, Asia and others.
- **Import SAP2000** `.s2k` models (frames, supports, diaphragms, load patterns and combinations; areas are not imported).
- **Export DXF** of the model geometry.
- Plain-text `.cef` model format (UTF-8, human readable and extensible).

### Equivalent lateral force (FHE / ELF)

- **NSR-10 Title A** and **ASCE 7-16** equivalent lateral force methods.
- Automatic level detection, rigid diaphragms and master nodes at the center of mass.
- Self-weight computed at analysis time and mass-source cases.
- Generates `FHE_X` / `FHE_Y` load cases with optional accidental torsion (`+e`, `-e`).

### Structural design module (experimental)

- **Reinforced concrete (NSR-10 Title C / ACI 318-19):** beams, columns with P-Mx-My interaction, beam-column joints, strong-column / weak-beam check, isolated footings, development and lap lengths.
- **Steel (AISC 360-10 / NSR-10 Title F):** tension, compression, flexure, shear and H1 interaction for I, channel, angle, HSS and solid sections.
- **Connections:** bolt groups, fillet-weld groups, base plates and anchors.
- **Walls and slabs** designed from shell results (Wood-Armer, punching shear, boundary elements, reinforcement meshes).
- **Outputs:** persistent results inside the model file, text reports, **DXF drawings** (axes, plans, elevations, reinforcement details) and bar schedules in CSV.

> The design and FHE modules are documented in the PDFs below. 

---

## Download

Precompiled binaries (no build required) are published on the
**[Releases](https://github.com/e45m/CEF3D_STRUCTURAL/releases/)** page.

| | |
|---|---|
| **Platform** | Windows 10 / 11, x64 |
| **Runtime** | .NET 10 (Windows Desktop) |
| **Install** | Download the latest release, extract it and run the executable |
| **Latest release** | [CEF3D Structural 12-2026](https://github.com/e45m/CEF3D_STRUCTURAL/releases/tag/CEF3DStructural12-2026) (30 Nov 2026) |

Previous releases: [11-2026](https://github.com/e45m/CEF3D_STRUCTURAL/releases/tag/CEF3DStructural11-2026) · [Initial release](https://github.com/e45m/CEF3D_STRUCTURAL/releases/tag/InitialTag)

---

## Documentation (PDF)

Technical documentation and the program manual are provided as PDF files:

| Document | Contents |
|---|---|
| **[Analysis engine: technical documentation and user guide](Docs/Documentacion_Analisis_CEF3D.pdf)** | Data model, `.cef` format, meshing, bar and shell formulation, MFC, solver, P-delta, post-processing, user interface, basic usage guide and verification cases |
| **[Structural design module](Docs/Documentacion_Diseno_CEF3D.pdf)** | Concrete, steel, connections, base plates, walls, slabs, DXF output, configuration parameters |
| **[Equivalent lateral force (FHE)](Docs/Documentacion_FHE_CEF3D.pdf)** | NSR-10 Title A and ASCE 7 theory, self-weight and masses, algorithm, wizard guide, worked example |

The documentation is written in Spanish.

---

## Quick start

1. Download the binaries from [Releases](https://github.com/e45m/CEF3D_STRUCTURAL/releases/).
2. `File → New`, choose units (default `kN, kg, m, C`).
3. `Model → Materials` and `Model → Sections`: pick them from the databases.
4. Draw nodes, bars and areas; assign sections and supports.
5. Define load cases, assign loads and create combinations.
6. Run `Analysis → Linear (F5)` or `Linear with P-delta (Shift+F5)`.
7. Review deformed shape, diagrams, reactions and tables under `Results`.

Example models (cantilever, continuous beam, frame, plates, P-delta column, buildings) are included in the `verification` folder with analytical references.

---

## Video channel

Tutorials and demonstrations of the program are on the
**[CEF3D STRUCTURAL YouTube channel](https://www.youtube.com/@CEF3DSTRUCTURAL)**.

<table>
<tr>
<td align="center"><a href="https://www.youtube.com/watch?v=DfwYxZ7AiQk"><img src="https://img.youtube.com/vi/DfwYxZ7AiQk/hqdefault.jpg" width="300" alt="CEF3D STRUCTURAL demo video 1"></a></td>
<td align="center"><a href="https://www.youtube.com/watch?v=TmsSrI0JBzg"><img src="https://img.youtube.com/vi/TmsSrI0JBzg/hqdefault.jpg" width="300" alt="CEF3D STRUCTURAL demo video 2"></a></td>
<td align="center"><a href="https://www.youtube.com/watch?v=84DHHHczHzo"><img src="https://img.youtube.com/vi/84DHHHczHzo/hqdefault.jpg" width="300" alt="CEF3D STRUCTURAL demo video 3"></a></td>
</tr>
</table>

[![Watch CEF3D STRUCTURAL on YouTube](https://img.shields.io/badge/▶%20Watch%20demos-YouTube-red?style=for-the-badge)](https://www.youtube.com/@CEF3DSTRUCTURAL)

---

## Screenshots

<!-- Add recent screenshots of CEF3D here (upload to /docs/images or drag into the GitHub editor):
![3D model with extruded sections](docs/images/model-3d.png)
![Bar moment diagram](docs/images/diagram-moments.png)
![Shell contour results](docs/images/shell-contours.png)
![Reinforcement detail DXF](docs/images/design-detail.png)
-->

---

## Resumen en español

**CEF3D STRUCTURAL** es un programa gratuito de análisis estructural 3D para Windows, escrito en C#. Analiza pórticos y estructuras con barras, placas y muros (elemento shell Mindlin–Reissner Q4-MITC4), restricciones cinemáticas y diafragmas rígidos, con análisis lineal y P-delta, y soporta modelos de más de un millón de grados de libertad. Incluye fuerza horizontal equivalente (NSR-10 Título A y ASCE 7), importación de SAP2000, exportación a DXF y un módulo de diseño en concreto reforzado (NSR-10 Título C, ACI 318-19) y acero (AISC 360-10, NSR-10 Título F). Los binarios están en [Releases](https://github.com/e45m/CEF3D_STRUCTURAL/releases/), los tutoriales en el [canal de YouTube](https://www.youtube.com/@CEF3DSTRUCTURAL) y la documentación técnica y el manual en los PDF indicados arriba.

---

## Legal disclaimer

**Professional use only.** This software is a technical tool for structural engineers. Users must hold the professional qualifications and licenses required by law to perform structural design. The final responsibility for structural integrity and result verification lies solely with the end user. The software is provided "as is" without any express or implied warranty or liability for damages arising from its use.

---

## Project status and roadmap

The analysis engine is **usable**. The design and equivalent-lateral-force modules are recent additions that still require broad validation. The project is under active development. Upcoming work focuses on performance optimization, expanding the element library, iterative P-delta, area loads and refining the user experience. Contributions and technical feedback are welcome through [Issues](https://github.com/e45m/CEF3D_STRUCTURAL/issues).
