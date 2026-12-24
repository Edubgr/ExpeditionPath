using System.Runtime.InteropServices;

namespace POE2Radar.ExpeditionOnly;

internal static class DarkTheme
{
    internal static readonly Color Background = Color.FromArgb(19,22,28);
    internal static readonly Color Surface = Color.FromArgb(29,34,43);
    internal static readonly Color Text = Color.FromArgb(223,229,239);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window,int attribute,ref int value,int size);

    internal static void Apply(Control root)
    {
        root.BackColor = root is Form ? Background : Surface;
        root.ForeColor = Text;
        if (root is Form form)
        {
            form.HandleCreated += (_,_) => { int enabled=1; DwmSetWindowAttribute(form.Handle,20,ref enabled,sizeof(int)); };
            if(form.IsHandleCreated) { int enabled=1; DwmSetWindowAttribute(form.Handle,20,ref enabled,sizeof(int)); }
        }
        if (root is Button button)
        {
            button.FlatStyle=FlatStyle.Flat; button.FlatAppearance.BorderColor=Color.FromArgb(67,80,100);
            button.FlatAppearance.MouseOverBackColor=Color.FromArgb(49,62,81);
            button.UseVisualStyleBackColor=false; button.Padding=new Padding(5,2,5,2);
        }
        if (root is TextBox text) { text.BorderStyle=BorderStyle.FixedSingle; text.BackColor=Background; }
        if (root is NumericUpDown numeric) { numeric.BorderStyle=BorderStyle.FixedSingle; numeric.BackColor=Background; }
        if (root is CheckedListBox list) list.BorderStyle=BorderStyle.FixedSingle;
        if (root is TabControl tabs)
        {
            tabs.DrawMode=TabDrawMode.OwnerDrawFixed;
            tabs.DrawItem += (_,e) =>
            {
                using var fill=new SolidBrush(e.Index==tabs.SelectedIndex?Color.FromArgb(43,59,80):Surface);
                e.Graphics.FillRectangle(fill,e.Bounds);
                TextRenderer.DrawText(e.Graphics,tabs.TabPages[e.Index].Text,tabs.Font,e.Bounds,Text,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
        }
        if (root is DataGridView grid)
        {
            grid.EnableHeadersVisualStyles=false; grid.BackgroundColor=Background; grid.BorderStyle=BorderStyle.None;
            grid.GridColor=Color.FromArgb(45,53,66);
            grid.DefaultCellStyle.BackColor=Surface; grid.DefaultCellStyle.ForeColor=Text;
            grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(43,71,105); grid.DefaultCellStyle.SelectionForeColor=Color.White;
            grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(24,29,37);
            grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(35,43,55); grid.ColumnHeadersDefaultCellStyle.ForeColor=Text;
            grid.RowHeadersDefaultCellStyle.BackColor=Surface;
        }
        foreach(Control child in root.Controls) Apply(child);
    }
}
