using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace TvtLobby.MissionEditor
{
    // Only the inspector needs a circle. Workbench keeps its native freeze radius
    // or a normal, editable XZ contour, including each vertex's terrain height.
    internal sealed class MapCircle
    {
        const int Count=64;
        const double Step=2*Math.PI/Count;
        public MapPoint Center;
        public double Radius=50;
        double angle, direction=1, previousY;
        public static bool Supports(MapRow row)
        {
            return row!=null && (row.Kind=="Zone"||row.Kind=="Area"||row.Kind=="Boundary"||row.Kind=="FreezeCircle");
        }

        public static MapCircle Read(MapRow row)
        {
            if(!Supports(row))return null;
            var pts=row.Points;
            if(row.Kind=="FreezeCircle")return new MapCircle{Center=pts.FirstOrDefault(),Radius=row.Radius};
            if(pts.Count!=Count)return null;
            // Check the order as well as the radius. An arbitrary 64-point zone
            // must never be regularized just because the user selected it.
            var c=new MapPoint{X=pts.Average(p=>p.X),Y=pts.Average(p=>p.Y),Z=pts.Average(p=>p.Z)};
            var ring=new MapCircle{Center=c,previousY=c.Y};
            ring.Radius=pts.Average(p=>ring.Distance(p));
            if(!(ring.Radius>=0.995 && ring.Radius<=100000))return null;
            ring.angle=Math.Atan2(pts[0].Z-c.Z,pts[0].X-c.X);
            if((pts[0].X-c.X)*(pts[1].Z-c.Z)<(pts[1].X-c.X)*(pts[0].Z-c.Z))ring.direction=-1;
            double tolerance=Math.Max(0.01,Math.Max(Math.Abs(c.X),Math.Abs(c.Z))*0.0000004);
            for(int i=0;i<Count;i++)
            {
                double a=ring.Angle(i);
                if(Math.Abs(pts[i].X-c.X-ring.Radius*Math.Cos(a))>tolerance ||
                   Math.Abs(pts[i].Z-c.Z-ring.Radius*Math.Sin(a))>tolerance)return null;
            }
            ring.Radius=Math.Max(1,Math.Round(ring.Radius,2));
            return ring;
        }
        public static MapCircle Fit(List<MapPoint> pts)
        {
            var ring=new MapCircle();
            if(pts.Count==0)return ring;
            var c=new MapPoint{X=(pts.Min(p=>p.X)+pts.Max(p=>p.X))/2,Z=(pts.Min(p=>p.Z)+pts.Max(p=>p.Z))/2,Y=pts.Average(p=>p.Y)};
            ring.Center=c;
            if(pts.Count>1)ring.Radius=Math.Max(1,Math.Min(100000,Math.Round(pts.Max(p=>ring.Distance(p)),2)));
            return ring;
        }
        double Angle(int i){return angle+direction*i*Step;}
        public double Distance(MapPoint p)
        {
            double dx=p.X-Center.X,dz=p.Z-Center.Z;
            return Math.Sqrt(dx*dx+dz*dz);
        }
        public void Write(MapRow row)
        {
            if(row.Kind=="FreezeCircle")
            {
                row.Radius=Radius;
                row.WarnRadius=Math.Min(row.WarnRadius,Radius);
                if(Center!=null && row.Points.Count==0)row.Points.Add(Center);
                return;
            }
            if(Center==null)return;
            var pts=row.Points;
            if(pts.Count!=Count)
            {
                pts.Clear();
                for(int i=0;i<Count;i++)pts.Add(new MapPoint{Y=previousY});
            }
            for(int i=0;i<Count;i++)
            {
                double a=Angle(i);
                pts[i].X=Center.X+Radius*Math.Cos(a);
                pts[i].Z=Center.Z+Radius*Math.Sin(a);
                pts[i].Y+=Center.Y-previousY;
            }
            previousY=Center.Y;
        }
    }

    public sealed partial class MapCanvas
    {
        internal MapCircle Circle {get;private set;}
        bool resizing,exactRadius;
        double warningAtDragStart;
        MapPoint previewEdge;

        internal void LoadShape()
        {
            Circle=MapCircle.Read(Draft);
            previewEdge=null;
            exactRadius=resizing=moving=false;
            dragVertex=SelectedVertex=-1;
        }
        internal void ChangeShape(bool circle)
        {
            if(Locked||!MapCircle.Supports(Draft)||Draft.Kind=="FreezeCircle")return;
            MapPoint pending=Drawing&&Circle!=null?Circle.Center:null;
            LoadShape();
            if(circle)
            {
                if(Circle==null)
                {
                    Circle=MapCircle.Fit(Draft.Points);
                    Drawing=Draft.Points.Count<2;
                    if(Draft.Points.Count>1){Draft.Points.Clear();Circle.Write(Draft);NotifyChange();}
                }
            }
            else
            {
                if(pending!=null && Draft.Points.Count==0)Draft.Points.Add(pending);
                Circle=null;
                Drawing=Draft.Points.Count<3;
            }
            Invalidate();
        }
        internal void SetRadius(double value)
        {
            if(Circle==null||Locked)return;
            Circle.Radius=Math.Round(Math.Max(1,Math.Min(Draft.Kind=="FreezeCircle"?5000:100000,value)),2);
            exactRadius=true;
            Drawing=Circle.Center==null;
            previewEdge=null;
            Circle.Write(Draft);
            NotifyChange();
        }
        bool CircleMouseDown(MouseEventArgs e)
        {
            if(Circle.Center==null)
            {
                Circle.Center=lastWorld;
                if(exactRadius)SetRadius(Circle.Radius);
                else {Drawing=true;NotifyChange();}
                return true;
            }
            double distance=Circle.Distance(lastWorld);
            if(Drawing)
            {
                if(distance>=1)SetRadius(distance);
                return true;
            }
            double pixels=distance*Projection.PixelsPerMetre;
            if((ModifierKeys&Keys.Shift)!=0 || pixels<Math.Min(12,Circle.Radius*Projection.PixelsPerMetre*0.55))moving=true;
            else if(Math.Abs((distance-Circle.Radius)*Projection.PixelsPerMetre)<10)
            {resizing=true;warningAtDragStart=Draft.WarnRadius;}
            else return false;
            Capture=true;
            return true;
        }
        void CircleMouseMove(MapPoint world)
        {
            if(Circle.Center==null)return;
            if(Drawing){previewEdge=world;Invalidate();}
            else if(resizing)
            {
                if(Draft.Kind=="FreezeCircle")Draft.WarnRadius=warningAtDragStart;
                SetRadius(Circle.Distance(world));
            }
            else if(moving)
            {
                Circle.Center.X+=world.X-lastWorld.X;
                Circle.Center.Z+=world.Z-lastWorld.Z;
                Circle.Write(Draft);
                NotifyChange();
            }
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            previewEdge=null;Invalidate();
        }
        void ClearPreview()
        {
            if(!Drawing || Circle.Center==null)return;
            Circle.Center=null;previewEdge=null;
            Draft.Points.Clear();NotifyChange();
        }
        void DrawCircleHandles(Graphics g)
        {
            var c=Circle.Center;
            if(c==null)return;
            PointF start=Projection.Screen(c.X,c.Z);
            double metres=previewEdge==null?Circle.Radius:Math.Min(Draft.Kind=="FreezeCircle"?5000:100000,Circle.Distance(previewEdge));
            double a=previewEdge==null?0:Math.Atan2(c.Z-previewEdge.Z,previewEdge.X-c.X);
            float r=(float)(metres*Projection.PixelsPerMetre);
            var end=new PointF(start.X+r*(float)Math.Cos(a),start.Y+r*(float)Math.Sin(a));
            using(var pen=new Pen(Color.Gold,1.5f){DashStyle=DashStyle.Dash})
            {
                if(Drawing && r>0)g.DrawEllipse(pen,start.X-r,start.Y-r,2*r,2*r);
                g.DrawLine(pen,start,end);
            }
            g.FillEllipse(Brushes.Gold,start.X-5,start.Y-5,10,10);
            g.DrawEllipse(Pens.Black,start.X-5,start.Y-5,10,10);
            g.FillRectangle(Brushes.Gold,end.X-4,end.Y-4,8,8);
            g.DrawRectangle(Pens.Black,end.X-4,end.Y-4,8,8);
            string text=metres.ToString("0.##")+" m";
            SizeF size=g.MeasureString(text,Font);
            float x=Math.Max(0,Math.Min(Width-size.Width-10,(start.X+end.X)/2-size.Width/2));
            float y=Math.Max(0,Math.Min(Height-size.Height-5,(start.Y+end.Y)/2-25));
            g.FillRectangle(Brushes.Black,x,y,size.Width+8,size.Height+4);
            g.DrawString(text,Font,Brushes.Gold,x+4,y+2);
        }
    }
}
