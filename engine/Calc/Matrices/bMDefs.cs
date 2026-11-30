namespace CEF.matrixImpl;
using T = double;
internal partial class BandedMatrix
{
    struct Profile
    {
      public int start;
      public int end;
    }
    private int Rows;
    private int Columns;
    public int getRows() => Rows;
    public int getCols() => Columns;
    private T[][] rawMtrx;
    private Profile[] p; 
    private Profile[] vp; 
    private readonly int compactThreshold;
    int helper; 
}