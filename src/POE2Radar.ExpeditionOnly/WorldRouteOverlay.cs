using POE2Radar.Core.Game;
using System.Drawing.Drawing2D;

namespace POE2Radar.ExpeditionOnly;

internal sealed class WorldRouteOverlay : Form
{
    ExpeditionPlanner.PlanResult? route;
    readonly float[] camera = new float[16];
    POE2Radar.Core.Game.Vector3 start;
    float radius;
    bool reposition;

    public WorldRouteOverlay()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.Fuchsia;
        TransparencyKey = Color.Fuchsia;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x20 | 0x08000000; return cp; }
    }

    public void SetRoute(ExpeditionPlanner.PlanResult plan, POE2Radar.Core.Game.Vector3 detonator, float radiusGrid, float[] matrix, bool requiresReposition)
    {
        route = plan;
        start = detonator;
        radius = radiusGrid * Poe2.WorldToGridRatio;
        matrix.CopyTo(camera, 0);
        reposition = requiresReposition;
        Invalidate();
    }

    bool Project(POE2Radar.Core.Game.Vector3 world, out PointF point)
    {
        bool valid = WorldProjection.TryProject(world, camera, ClientSize.Width, ClientSize.Height, out var screen);
        point = new(screen.X, screen.Y);
        return valid && screen.X > -ClientSize.Width && screen.X < ClientSize.Width * 2 &&
            screen.Y > -ClientSize.Height && screen.Y < ClientSize.Height * 2;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (route is null) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pathPen = new Pen(Color.OrangeRed, 2);
        using var circlePen = new Pen(Color.MediumOrchid, 2);
        using var centerPen = new Pen(Color.LightGreen, 2);
        using var backing = new SolidBrush(Color.FromArgb(25, 25, 25));
        using var ink = new SolidBrush(Color.White);
        using var font = new Font("Segoe UI", 12, FontStyle.Bold);
        if (reposition)
        {
            const string warning = "ROTA REVISADA: remova e reposicione todos os explosivos.";
            var size = g.MeasureString(warning, font);
            float x = Math.Max(8, (ClientSize.Width - size.Width) / 2);
            g.FillRectangle(backing, x - 6, 80, size.Width + 12, size.Height + 8);
            g.DrawString(warning, font, ink, x, 84);
        }
        bool havePrevious = Project(start, out var previous);
        var previousWorld = start;
        foreach (var step in route.Steps)
        {
            bool haveCenter = Project(step.World, out var center);
            if (step.LinkPath is { Count: > 1 } link)
            {
                bool haveLinkPoint=false; PointF linkPoint=default;
                for (int i=0;i<link.Count;i++)
                {
                    var world = new POE2Radar.Core.Game.Vector3 {
                        X=link[i].X*Poe2.WorldToGridRatio,Y=link[i].Y*Poe2.WorldToGridRatio,
                        Z=previousWorld.Z+(step.World.Z-previousWorld.Z)*i/Math.Max(1,link.Count-1)
                    };
                    bool valid = Project(world,out var point);
                    if (valid && haveLinkPoint) g.DrawLine(pathPen,linkPoint,point);
                    linkPoint=point; haveLinkPoint=valid;
                }
            }
            else if (havePrevious && haveCenter) g.DrawLine(pathPen, previous, center);
            previousWorld = step.World;
            previous = center;
            havePrevious = haveCenter;
            for (int i = 0; i < 48; i++)
            {
                var a = step.World; var b = step.World;
                float angle = i * 2 * MathF.PI / 48, nextAngle = (i + 1) * 2 * MathF.PI / 48;
                a.X += MathF.Cos(angle) * radius; a.Y += MathF.Sin(angle) * radius;
                b.X += MathF.Cos(nextAngle) * radius; b.Y += MathF.Sin(nextAngle) * radius;
                if (Project(a, out var p) && Project(b, out var q)) g.DrawLine(circlePen, p, q);
            }
            if (!haveCenter || center.X < -30 || center.X > ClientSize.Width + 30 || center.Y < -30 || center.Y > ClientSize.Height + 30) continue;
            g.DrawEllipse(centerPen, center.X - 8, center.Y - 8, 16, 16);
            g.DrawLine(centerPen, center.X - 13, center.Y, center.X + 13, center.Y);
            g.DrawLine(centerPen, center.X, center.Y - 13, center.X, center.Y + 13);
            string label = "Bomba " + step.Index;
            var size = g.MeasureString(label, font);
            g.FillRectangle(backing, center.X - size.Width / 2 - 3, center.Y - size.Height - 16, size.Width + 6, size.Height + 2);
            g.DrawString(label, font, ink, center.X - size.Width / 2, center.Y - size.Height - 15);
        }
    }
}
