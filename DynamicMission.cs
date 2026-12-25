using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TvtLobby.MissionEditor
{
    // Workbench in edit mode may have no AI road network. Feed a bounded sample of
    // terrain centerline segments to the same annulus solver. Never persist these.
    public sealed partial class MapTopology
    {
        public float[] PreviewRoads(RandomStartData data)
        {
            var c=data.Dynamic;
            if(c==null||(c.AttackMode!=2&&c.DefenseMode!=2))return new float[0];
            var locations=data.Points.Where(p=>p.Variant=="DM.Objective").ToList();
            var rng=new Random();
            var output=new List<float>();
            // Separate samples prevent a large attack annulus starving a small defense radius.
            var ranges=new List<double[]>();
            if(c.AttackMode==2)ranges.Add(new[]{c.AttackMin*c.AttackMin,c.AttackMax*c.AttackMax});
            if(c.DefenseMode==2)ranges.Add(new[]{c.DefenseMin*c.DefenseMin,c.DefenseMax*c.DefenseMax});
            int buckets=locations.Count*ranges.Count;
            if(buckets==0)return new float[0];
            int cap=Math.Min(160,4096/buckets);
            var selected=Enumerable.Range(0,buckets).Select(i=>new List<float[]>()).ToArray();
            var counts=new int[buckets];
            foreach(var f in features)
            {
                if(f.Kind!=0||f.Line==null||f.Line.PointCount<2)continue;
                var path=f.Line.PathPoints;var kinds=f.Line.PathTypes;
                for(int i=1;i<path.Length;i++)
                {
                    if((kinds[i]&7)==0)continue;
                    var a=path[i-1];var b=path[i];
                    double dx=b.X-a.X,dz=b.Y-a.Y;
                    double span=dx*dx+dz*dz;if(span<0.01)continue;
                    int bucket=0;
                    foreach(var location in locations)
                    {
                        double x=a.X-location.X,z=a.Y-location.Z;
                        double t=Math.Max(0,Math.Min(1,-(x*dx+z*dz)/span));
                        double near=(x+t*dx)*(x+t*dx)+(z+t*dz)*(z+t*dz);
                        double far=Math.Max(x*x+z*z,(x+dx)*(x+dx)+(z+dz)*(z+dz));
                        foreach(var range in ranges)
                        {
                            int index=bucket++;
                            if(near>range[1]||far<range[0])continue;
                            var sample=selected[index];
                            int k=rng.Next(++counts[index]);
                            if(sample.Count<cap)sample.Add(new[]{a.X,a.Y,b.X,b.Y});
                            else if(k<cap)sample[k]=new[]{a.X,a.Y,b.X,b.Y};
                        }
                    }
                }
            }
            foreach(var sample in selected)foreach(var segment in sample)output.AddRange(segment);
            return output.ToArray();
        }
    }
    public sealed class DynamicSettings
    {
        public const int EditorVersion=3;
        public int AttackColor{get;set;} public int DefenseColor{get;set;}
        public Color SideColor(bool attack){return Color.FromArgb(255,Color.FromArgb(attack?AttackColor:DefenseColor));}
        public int Enabled{get;set;} public int AttackMode{get;set;} public int DefenseMode{get;set;}
        public int RandomDefense{get;set;} public int ClearTrees{get;set;} public int Boundary{get;set;}
        public int Arrow{get;set;} public int EvacOrigin{get;set;}
        public double AttackMin{get;set;} public double AttackMax{get;set;}
        public double DefenseMin{get;set;} public double DefenseMax{get;set;}
        public double Width{get;set;} public double Depth{get;set;} public double Gap{get;set;}
        public double LineWidth{get;set;} public double FrontlineOffset{get;set;}
        public double Radius{get;set;} public double EvacRadius{get;set;}
        public string Task{get;set;} public string Attack{get;set;} public string Defense{get;set;}
        public List<string> Excluded{get;set;}
        public DynamicSettings()
        {
            AttackColor=0xE5544D;DefenseColor=0x429DED;
            AttackMode=2;DefenseMode=1;Arrow=1;AttackMin=3800;AttackMax=4200;DefenseMax=300;
            Width=4000;Depth=2000;Gap=15;LineWidth=20;Radius=800;EvacRadius=1000;
            Task=Attack=Defense="";Excluded=new List<string>();
        }
    }
    public sealed class DynamicLine
    {
        public int Role{get;set;} public int Closed{get;set;} public double LineWidth{get;set;}
        public List<double> X{get;set;} public List<double> Z{get;set;}
    }
    public sealed class DynamicPreview
    {
        public double X{get;set;} public double Z{get;set;} public double AX{get;set;} public double AZ{get;set;}
        public double DX{get;set;} public double DZ{get;set;} public string Location{get;set;}
        public List<DynamicLine> Lines{get;set;}
    }
    public sealed partial class RandomStartsPanel
    {
        static readonly string[] Modes={"Original","Near objective","Random road","Random terrain","Author points"};
        static readonly string[] TaskClasses={"tvtLobby_RaiseFlagModule","tvtLobby_ZoneCaptureModule","tvtLobby_DestructionTask","tvtLobby_EvacuationTask","tvtLobby_EliminationTask"};
        static readonly string[] TaskLabels={"Flag control","Zone control","Destruction","Evacuation","Elimination"};
        public Action<string> DynamicRequest;
        bool dynamicOpen,refreshingPoint;
        string dynamicRole="DM.Objective";
        DynamicPreview dynamicPreview;
        TableLayoutPanel dynamicPanel;
        TextBox locationName;
        Label resultText,counts;
        static bool DynamicPoint(StartPoint p){return (p.Variant??"").StartsWith("DM.",StringComparison.Ordinal);}
        public void OpenDynamic()
        {
            if(view==null||view.DynamicVersion!=DynamicSettings.EditorVersion){Tell("Reload the updated addon in Workbench to use Dynamic Mission.");return;}
            if(!String.IsNullOrEmpty(view.RandomStartsProblem)){Tell(view.RandomStartsProblem);return;}
            if(!Select(new string[0]))return;
            SwitchDynamic(true);adding=false;
            Tell("Choose an objective, then place locations on the map. Apply saves the complete setup.");
        }
        void SwitchDynamic(bool show)
        {
            if(show==dynamicOpen)return;
            adding=false;dynamicOpen=show;frame.Visible=!show;AutoScrollPosition=Point.Empty;
            if(show)BuildDynamic();
            else if(dynamicPanel!=null)dynamicPanel.Visible=false;
            canvas.Invalidate();
        }
        void DynamicRow(Control control,int height=0,int col=0,int span=2)
        {
            int row=dynamicPanel.RowCount;
            if(col==0)
            {
                dynamicPanel.RowCount++;
                dynamicPanel.RowStyles.Add(height>0?new RowStyle(SizeType.Absolute,height):new RowStyle(SizeType.AutoSize));
            }
            else row--;
            control.Dock=DockStyle.Fill;dynamicPanel.Controls.Add(control,col,row);dynamicPanel.SetColumnSpan(control,span);
        }
        void Heading(string title){var label=EditorTheme.Label(title,10,EditorTheme.Amber,true);label.Margin=new Padding(3,12,3,5);DynamicRow(label);}
        void Pair(string title,Control control)
        {
            var label=EditorTheme.Label(title,9);label.TextAlign=ContentAlignment.MiddleLeft;
            DynamicRow(label,34,0,1);DynamicRow(control,0,1,1);
        }
        EditorCombo ChoiceBox(string[] items,int current,Action<int> write,bool redraw=false)
        {
            var box=new EditorCombo();box.Items.AddRange(items);
            if(current>=0&&current<items.Length)box.SelectedIndex=current;
            box.SelectedIndexChanged+=(s,e)=>{
                if(box.SelectedIndex<0||box.IsDisposed)return;
                write(box.SelectedIndex);Commit();
                if(redraw&&IsHandleCreated)BeginInvoke((Action)(()=>{if(dynamicOpen&&!IsDisposed)BuildDynamic();}));
            };
            return box;
        }
        void DistanceField(string title,double value,Action<double> change,int minimum=0,int increment=25)
        {
            var number=new NumericUpDown{Minimum=minimum,Maximum=100000,Value=(decimal)Math.Max(minimum,Math.Min(100000,value)),Increment=increment,BackColor=EditorTheme.Input,ForeColor=EditorTheme.Text};
            number.ValueChanged+=(s,e)=>{change((double)number.Value);Commit();};
            Pair(title,number);
        }
        void Toggle(string title,int value,Action<int> write)
        {
            var button=new EditorToggle{Text=title,Checked=value!=0,AutoSize=true};
            button.CheckedChanged+=(s,e)=>{write(button.Checked?1:0);Commit();};DynamicRow(button,35);
        }
        void Deploy(DynamicSettings c,bool attack,string[] factions)
        {
            Heading(attack?"Attack":"Defense");
            var side=new TableLayoutPanel{ColumnCount=2,RowCount=1,Margin=Padding.Empty};
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            side.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,40));
            var faction=ChoiceBox(factions,Array.IndexOf(factions,attack?c.Attack:c.Defense),i=>{if(attack)c.Attack=factions[i];else c.Defense=factions[i];},true);
            faction.Dock=DockStyle.Fill;side.Controls.Add(faction,0,0);
            var swatch=new Button{Name=attack?"AttackColor":"DefenseColor",AccessibleName=attack?"Attack color":"Defense color",
                FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill,Cursor=Cursors.Hand,BackColor=c.SideColor(attack),UseVisualStyleBackColor=false};
            swatch.FlatAppearance.BorderColor=EditorTheme.Muted;
            var tip=new ToolTip();
            string hint=attack?"Attack arrow and rear limit":"Defense front limit or radius";
            tip.SetToolTip(swatch,hint+"  #"+(swatch.BackColor.ToArgb()&0xFFFFFF).ToString("X6"));
            swatch.Disposed+=(s,e)=>tip.Dispose();
            swatch.Click+=(s,e)=>{
                using(var picker=new ColorDialog{Color=swatch.BackColor,FullOpen=true}){
                    if(picker.ShowDialog(this)==DialogResult.OK)swatch.BackColor=picker.Color;
                }
            };
            swatch.BackColorChanged+=(s,e)=>{
                int rgb=swatch.BackColor.ToArgb()&0xFFFFFF;
                if(attack)c.AttackColor=rgb;else c.DefenseColor=rgb;
                tip.SetToolTip(swatch,hint+"  #"+rgb.ToString("X6"));
                Commit(keepDynamicPreview:true);
            };
            side.Controls.Add(swatch,1,0);
            Pair("Faction",side);
            int mode=attack?c.AttackMode:c.DefenseMode;
            Pair("Placement",ChoiceBox(Modes,mode,i=>{if(attack)c.AttackMode=i;else c.DefenseMode=i;},true));
            if(mode>=1&&mode<=3)
            {
                DistanceField("Min (m)",attack?c.AttackMin:c.DefenseMin,v=>{if(attack)c.AttackMin=v;else c.DefenseMin=v;});
                DistanceField("Max (m)",attack?c.AttackMax:c.DefenseMax,v=>{if(attack)c.AttackMax=v;else c.DefenseMax=v;});
            }
            if(!attack&&mode!=0)Pair("Rotation",ChoiceBox(new[]{"Original","Random 360°"},c.RandomDefense,i=>c.RandomDefense=i));
        }
        void PlaceDynamic(string role)
        {
            dynamicRole="DM."+role;adding=true;canvas.Focus();
            Tell("Click to place "+role.ToLowerInvariant()+" points. Esc stops placement. Drag to move a point.");
        }
        void RefreshLocation()
        {
            if(locationName==null||locationName.IsDisposed)return;
            var point=selected.Count==1?draft.Points.FirstOrDefault(p=>selected.Contains(p.Id)):null;
            refreshingPoint=true;locationName.Text=point==null?"":point.Name;
            locationName.Enabled=point!=null&&point.ReadOnly==0;refreshingPoint=false;
            counts.Text=String.Format("Objective {0}   /   Attack {1}   /   Defense {2}",draft.Points.Count(p=>p.Variant=="DM.Objective"),draft.Points.Count(p=>p.Variant=="DM.Attack"),draft.Points.Count(p=>p.Variant=="DM.Defense"));
        }
        void BuildDynamic()
        {
            int offset=-AutoScrollPosition.Y;
            SuspendLayout();
            if(dynamicPanel!=null){Controls.Remove(dynamicPanel);dynamicPanel.Dispose();}
            var c=draft.Dynamic;
            if(c.Excluded==null)c.Excluded=new List<string>();
            dynamicPanel=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=2,Padding=new Padding(6,0,8,14)};
            dynamicPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,94));
            dynamicPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
            dynamicPanel.SuspendLayout();
            Toggle("Enable Dynamic Mission",c.Enabled,i=>c.Enabled=i);
            var tasks=view.Objectives.Where(t=>t.Slots>0&&TaskClasses.Contains(t.TaskClass)).ToArray();
            int index=Array.FindIndex(tasks,t=>t.Key==c.Task);
            Heading("Objective");
            if(tasks.Length>0)
            {
                DynamicRow(ChoiceBox(tasks.Select(t=>t.Key).ToArray(),index,i=>c.Task=tasks[i].Key,true),36);
                if(index>=0)DynamicRow(EditorTheme.Label(TaskLabels[Array.IndexOf(TaskClasses,tasks[index].TaskClass)],9,EditorTheme.Muted));
            }
            else DynamicRow(EditorTheme.Label("Add an enabled task on the Objectives page.",9,EditorTheme.Muted));
            if(index>=0&&tasks[index].TaskClass=="tvtLobby_EvacuationTask")
            {
                var hint=EditorTheme.Label("Award evacuation to the attacking side. This radius replaces the source and destination zones.",9,EditorTheme.Muted);
                hint.MaximumSize=new Size(282,0);DynamicRow(hint);
                Pair("Radius from",ChoiceBox(new[]{"Objective","Defense start"},c.EvacOrigin,i=>c.EvacOrigin=i));
                DistanceField("Distance (m)",c.EvacRadius,v=>c.EvacRadius=v);
            }
            Heading("Map locations");
            counts=EditorTheme.Label("",9,EditorTheme.Muted);DynamicRow(counts);
            DynamicRow(EditorTheme.Button("+ Objective location",()=>PlaceDynamic("Objective"),true),37);
            DynamicRow(EditorTheme.Button("+ Attack",()=>PlaceDynamic("Attack")),36,0,1);
            DynamicRow(EditorTheme.Button("+ Defense",()=>PlaceDynamic("Defense")),0,1,1);
            locationName=new TextBox{BackColor=EditorTheme.Input,ForeColor=EditorTheme.Text};
            locationName.TextChanged+=(s,e)=>{
                if(refreshingPoint||selected.Count!=1)return;
                var p=draft.Points.FirstOrDefault(x=>selected.Contains(x.Id));
                if(p!=null&&p.ReadOnly==0){p.Name=locationName.Text;Commit();}
            };
            Pair("Point name",locationName);
            DynamicRow(EditorTheme.Button("Delete selected points",DeleteSelected),36);
            var groups=(view.StartObjects??new List<StartObject>()).Where(o=>o.Kind==0&&!String.IsNullOrEmpty(o.EngineKey)).OrderBy(o=>o.Name).ToArray();
            var factions=groups.Select(g=>g.EngineKey).Distinct().OrderBy(t=>t).ToArray();
            Deploy(c,true,factions);Deploy(c,false,factions);
            Heading("Keep groups at original positions");
            var exclusions=new CheckedListBox{CheckOnClick=true,BackColor=EditorTheme.Input,ForeColor=EditorTheme.Text,BorderStyle=BorderStyle.None,IntegralHeight=false};
            var candidates=groups.Where(g=>g.EngineKey==c.Attack||g.EngineKey==c.Defense||c.Excluded.Contains(g.Key)).ToArray();
            foreach(var group in candidates)exclusions.Items.Add(group.EngineKey+" · "+group.Name,c.Excluded.Contains(group.Key));
            exclusions.ItemCheck+=(s,e)=>{string key=candidates[e.Index].Key;c.Excluded.Remove(key);if(e.NewValue==CheckState.Checked)c.Excluded.Add(key);Commit();};
            DynamicRow(exclusions,125);
            Toggle("Clear trees around formations",c.ClearTrees,i=>c.ClearTrees=i);
            Heading("Battlefield");
            Pair("Limits",ChoiceBox(new[]{"Frontline","Defense radius","Unlimited"},c.Boundary,i=>c.Boundary=i,true));
            if(c.Boundary==0)
            {
                DistanceField("Width (m)",c.Width,v=>c.Width=v,1);
                DistanceField("Depth (m)",c.Depth,v=>c.Depth=v,1);
                DistanceField("Gap (m)",c.Gap,v=>c.Gap=v,0,1);
                DistanceField("Offset (m)",c.FrontlineOffset,v=>c.FrontlineOffset=v,-100000);
                var limitsHint=EditorTheme.Label("Width and depth are full spans. Gap is the clear space between lines. Positive offset moves the frontline toward the attackers, negative toward the defenders. The objective stays fixed.",9,EditorTheme.Muted);
                limitsHint.MaximumSize=new Size(282,0);DynamicRow(limitsHint);
            }
            else if(c.Boundary==1)DistanceField("Radius (m)",c.Radius,v=>c.Radius=v,1);
            if(c.Boundary!=2)DistanceField("Line width (m)",c.LineWidth,v=>c.LineWidth=v,1,1);
            Pair("Attack arrow",ChoiceBox(new[]{"Hidden","Both sides","Attack only","Defense only"},c.Arrow,i=>c.Arrow=i));
            Heading("Workbench preview");
            DynamicRow(EditorTheme.Button("Randomize preview",()=>RequestDynamic("dynamicpreview"),true),37);
            DynamicRow(EditorTheme.Button("Validate locations",()=>RequestDynamic("dynamicvalidate")),37);
            resultText=EditorTheme.Label("",9,EditorTheme.Muted);resultText.MaximumSize=new Size(282,0);DynamicRow(resultText);
            DynamicRow(EditorTheme.Button("Clear preview",()=>{dynamicPreview=null;resultText.Text="";canvas.Invalidate();}),35);
            dynamicPanel.ResumeLayout(true);
            Controls.Add(dynamicPanel);RefreshLocation();ResumeLayout(true);
            AutoScrollPosition=new Point(0,offset);
        }
        void RequestDynamic(string operation)
        {
            if(DynamicRequest==null)return;
            if(draft.Dynamic.Enabled==0){Tell("Enable Dynamic Mission first.");return;}
            string error=ValidateDraft();if(error!=null){Tell(error);return;}
            adding=false;resultText.Text="Checking positions in Workbench…";DynamicRequest(operation);
        }
        public void ShowDynamicPreview(MapReply reply)
        {
            dynamicPreview=reply.DynamicPreview;
            if(resultText!=null&&!resultText.IsDisposed)resultText.Text=reply.Message;
            canvas.Invalidate();
        }
        void DrawDynamic(Graphics g,MapProjection projection)
        {
            var data=dynamicPreview;if(data==null)return;
            var attackColor=draft.Dynamic.SideColor(true);var defenseColor=draft.Dynamic.SideColor(false);
            foreach(var line in data.Lines)
            {
                var points=line.X.Select((x,i)=>projection.Screen(x,line.Z[i])).ToArray();
                var color=line.Role==2||line.Role==6?defenseColor:line.Role==4?EditorTheme.Amber:attackColor;
                float stroke=line.LineWidth>0?(float)Math.Max(1,line.LineWidth*projection.PixelsPerMetre):3f;
                using(var pen=new Pen(color,stroke))
                {
                    pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                    if(line.Role>=5&&points.Length>0)g.DrawEllipse(pen,points[0].X-3,points[0].Y-3,6,6);
                    if(line.Role==3&&points.Length>=3)using(var brush=new SolidBrush(color))g.FillPolygon(brush,points);
                    if(line.Closed!=0&&points.Length>=3)g.DrawPolygon(pen,points);
                    else if(points.Length>=2)g.DrawLines(pen,points);
                }
            }
            var goal=projection.Screen(data.X,data.Z);var attack=projection.Screen(data.AX,data.AZ);var defense=projection.Screen(data.DX,data.DZ);
            Label(g,"Attack",attack.X+10,attack.Y-24,attackColor);
            Label(g,"Defense",defense.X+10,defense.Y-24,defenseColor);
            Label(g,draft.Dynamic.Task,goal.X+10,goal.Y-24,EditorTheme.Amber);
        }
    }
}
