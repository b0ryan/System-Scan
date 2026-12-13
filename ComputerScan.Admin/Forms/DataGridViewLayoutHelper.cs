using System.Drawing;
using System.Windows.Forms;

namespace ComputerScan.Admin.Forms
{
    internal static class DataGridViewLayoutHelper
    {
        public static void ApplyStandardHeaders(DataGridView grid)
        {
            if (grid == null) return;
            grid.EnableHeadersVisualStyles = true;
            grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 2, 6, 2);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            var headerH = grid.Font.Height + 20;
            if (headerH < 38) headerH = 38;
            grid.ColumnHeadersHeight = headerH;
            var rowH = grid.Font.Height + 10;
            if (rowH < 26) rowH = 26;
            grid.RowTemplate.MinimumHeight = rowH;
            grid.RowTemplate.Height = rowH;
        }
    }
}