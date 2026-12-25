using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace TvtLobby.MissionEditor
{
    public sealed class MapWindow : Form
    {
        private readonly Session session;
        private readonly MapCanvas canvas=new MapCanvas();
        private readonly ListBox objects=new ListBox();
        private readonly MapAppearanceEditor properties=new MapAppearanceEditor();
        private readonly TextBox entityName=new TextBox {Dock=DockStyle.Top};
        private readonly DataGridView vertices=new DataGridView();
        private readonly FlowLayoutPanel shapeTools=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
        private readonly EditorCombo shape=new EditorCombo{Width=100};
        private readonly NumericUpDown radius=new NumericUpDown{Minimum=1,Maximum=100000,DecimalPlaces=2,Width=88};
        private readonly Label radiusLabel=new EditorLabel{Text="Radius (m)",AutoSize=true,Margin=new Padding(5,7,0,0)};
        private readonly NumericUpDown warning=new NumericUpDown{Minimum=0,Maximum=5000,DecimalPlaces=2,Width=88};
        private readonly FlowLayoutPanel warningTools=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=Padding.Empty};
        private readonly CheckBox ground=new EditorToggle {Text="Project vertices onto terrain on Apply",Checked=true,AutoSize=true};
        private readonly Label status=new EditorLabel(), coordinates=new EditorLabel(), description=new EditorLabel();
        private readonly Label layerName=new EditorLabel{AutoSize=true,MaximumSize=new Size(310,0)};
        private readonly Button moveLayer=new EditorButton{AutoSize=true,Visible=false};
        private readonly FlowLayoutPanel tools=new FlowLayoutPanel();
        private readonly TableLayoutPanel body=new TableLayoutPanel();
        private readonly Timer imageTimer=new Timer {Interval=2000};
        private readonly ToolTip mapHelp=new ToolTip {AutoPopDelay=20000};
        private MapReply view;
        private MapAssets assets;
        private MapTopology topology;
        private string topologyResource,topologyStatus="";
        private FreezeZoneSettings freezeDraft;
        private FreezeZoneSettings savedFreezeSettings;
        private bool freezeDirty;
        private readonly RandomStartsPanel starts;
        private readonly Panel inspectorHost=new Panel{Dock=DockStyle.Fill};
        private TableLayoutPanel markerPane;
        private readonly TextBox search=new TextBox();
        private readonly Button orderUp=new EditorButton{Text="↑ Up",AutoSize=true},orderDown=new EditorButton{Text="↓ Down",AutoSize=true};
        private Point dragOrigin;
        private string dragKey;
        private int dropIndex=-1;
        private bool dropAfter;
        private List<string> pendingOrder;
        private readonly EditorCombo factionFilter=new EditorCombo();
        private bool busy,dirty,loading,connectionFailed;
        private int imageRetries;
        public MapWindow(Session value)
        {
            session=value;Text="tvtLobby | Mission Editor — Map";Size=new Size(1440,900);MinimumSize=new Size(1060,680);
            starts=new RandomStartsPanel(canvas){Visible=false};
            starts.CanActivate=()=>!busy&&view!=null&&DiscardAllowed(false);
            starts.Activated+=()=>{SetDraft(null,false);markerPane.Visible=false;starts.Visible=true;starts.BringToFront();};
            starts.SelectionChanged+=SyncStartSelection;
            starts.Changed+=()=>{FilterObjects();Text="tvtLobby | Mission Editor — Map"+(dirty||freezeDirty||starts.Dirty?" *":"");};
            starts.Message+=text=>status.Text=text;
            StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",9);BackColor=Color.FromArgb(28,32,34);ForeColor=Color.Gainsboro;
            AutoScaleMode=AutoScaleMode.Dpi;
            var frame=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(10)};
            frame.RowCount=4;frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.RowStyles.Add(new RowStyle(SizeType.Percent,100));frame.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
            tools.Dock=DockStyle.Fill;tools.AutoSize=true;
            Button("Refresh",()=>Run("snapshot"));Button("Apply",ApplyDrafts);
            Button("Discard draft",()=>{if(DiscardAllowed())SelectMapRow(canvas.Draft==null?"":canvas.Draft.Key);return Task.FromResult(0);});
            Button("Undo",()=>{if(starts.CanUndo){starts.Undo();return Task.FromResult(true);}return Run("undo");});Button("Redo",()=>{if(starts.CanRedo){starts.Redo();return Task.FromResult(true);}return Run("redo");});Button("Save world",()=>Run("save"));
            Button("Select in World Editor",()=>Run(starts.Active?"selectstarts":"select"));Button("Fit map",()=>{canvas.Fit();return Task.FromResult(0);});
            Button("Focus object",()=>{if(starts.Active)starts.FocusSelection();else canvas.FocusDraft();return Task.FromResult(0);});
            frame.Controls.Add(tools,0,0);
            var layers=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
            foreach(string title in new[]{"Map details","Place names","Groups","Vehicles","Automatic freeze zones","Player preview"}){string key=title;var check=new EditorToggle{Text=title,Checked=title!="Player preview"&&title!="Automatic freeze zones",AutoSize=true};check.CheckedChanged+=(s,e)=>{if(key=="Map details")canvas.ShowDetails=check.Checked;if(key=="Place names")canvas.ShowPlaces=check.Checked;if(key=="Groups")canvas.ShowGroups=check.Checked;if(key=="Vehicles")canvas.ShowVehicles=check.Checked;if(key=="Automatic freeze zones")canvas.ShowAutomatic=check.Checked;if(key=="Player preview")canvas.PlayerPreview=check.Checked;canvas.Invalidate();};layers.Controls.Add(check);}
            factionFilter.Width=150;factionFilter.SelectedIndexChanged+=(s,e)=>{canvas.FactionFilter=factionFilter.SelectedIndex<=0?"":((EditorFaction)factionFilter.SelectedItem).Key;canvas.Invalidate();};layers.Controls.Add(factionFilter);
            var phase=new EditorCombo{Width=120};phase.Items.AddRange(new object[]{"Waiting","Lobby","Pre-brief","Briefing","Freeze","Game","Debriefing"});phase.SelectedIndex=3;phase.SelectedIndexChanged+=(s,e)=>{canvas.PreviewPhase=new[]{2,4,8,16,32,32,64}[phase.SelectedIndex];canvas.PreviewFreeze=phase.SelectedIndex==4;canvas.Invalidate();};layers.Controls.Add(phase);frame.Controls.Add(layers,0,1);
            body.Dock=DockStyle.Fill;body.ColumnCount=3;body.RowCount=1;
            body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,220));body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,330));
            var left=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5};
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));left.RowStyles.Add(new RowStyle(SizeType.AutoSize));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.AutoSize));left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var create=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,AutoScroll=true};
            left.Resize+=(s,e)=>create.MaximumSize=new Size(0,Math.Max(130,left.ClientSize.Height-230));
            foreach(string kind in new[]{"Icon","Line","Area","Zone","FreezeCircle","Boundary"})
            {string type=kind;var add=new EditorButton{Text="+ "+(kind=="FreezeCircle"?"Freeze circle":kind=="Zone"?"Zone / freeze contour":kind=="Boundary"?"Battlefield boundary":kind)};add.Click+=(s,e)=>New(type);create.Controls.Add(add);}
            create.Controls.Add(EditorTheme.Button("+ Random start",()=>starts.StartAdding()));
            create.Controls.Add(EditorTheme.Button("Dynamic Mission",starts.OpenDynamic));
            starts.DynamicRequest=async op=>{if(!busy)await Run(op);};
            objects.Dock=DockStyle.Fill;objects.BackColor=Color.FromArgb(20,25,27);objects.ForeColor=Color.Gainsboro;objects.IntegralHeight=false;
            objects.DrawMode=DrawMode.OwnerDrawFixed;objects.ItemHeight=34;
            objects.DrawItem+=(s,e)=>{if(e.Index<0)return;bool selected=(e.State&DrawItemState.Selected)!=0;using(var brush=new SolidBrush(selected?Color.FromArgb(55,49,39):EditorTheme.Background))e.Graphics.FillRectangle(brush,e.Bounds);if(selected)using(var brush=new SolidBrush(EditorTheme.Amber))e.Graphics.FillRectangle(brush,e.Bounds.X,e.Bounds.Y,3,e.Bounds.Height);TextRenderer.DrawText(e.Graphics,objects.Items[e.Index].ToString(),objects.Font,new Rectangle(e.Bounds.X+10,e.Bounds.Y,e.Bounds.Width-16,e.Bounds.Height),EditorTheme.Text,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);};
            objects.SelectionMode=SelectionMode.MultiExtended;
            objects.SelectedIndexChanged+=(s,e)=>{if(loading)return;var selected=objects.SelectedItems.Cast<MapRow>().ToList();if(selected.Count>0&&selected.All(r=>r.Key.StartsWith("start:"))){if(!starts.Select(selected.Select(r=>r.Key.Substring(6))))RestoreSelection();return;}if(!DiscardAllowed(false)){RestoreSelection();return;}if(selected.Count>1){loading=true;objects.ClearSelected();objects.SelectedItem=selected.First(r=>!r.Key.StartsWith("start:"));loading=false;}LoadSelection();};
            objects.DoubleClick+=(s,e)=>{if(starts.Active)starts.FocusSelection();else canvas.FocusDraft();};
            var orderTools=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true};
            orderTools.Controls.Add(orderUp);orderTools.Controls.Add(orderDown);
            orderTools.Controls.Add(new EditorLabel{Text="Top item appears in front · drag to reorder",AutoSize=true,MaximumSize=new Size(210,0)});
            orderUp.Click+=async(s,e)=>await MoveOrder(-1);orderDown.Click+=async(s,e)=>await MoveOrder(1);
            objects.AllowDrop=true;
            objects.MouseDown+=(s,e)=>{dragOrigin=e.Location;var row=objects.SelectedItem as MapRow;dragKey=e.Button==MouseButtons.Left&&row!=null&&MapOrder.IsMarker(row)&&!row.ReadOnly?row.Key:null;};
            objects.MouseMove+=(s,e)=>{if(e.Button!=MouseButtons.Left||dragKey==null||busy||dirty||freezeDirty)return;var threshold=new Rectangle(dragOrigin.X-SystemInformation.DragSize.Width/2,dragOrigin.Y-SystemInformation.DragSize.Height/2,SystemInformation.DragSize.Width,SystemInformation.DragSize.Height);if(threshold.Contains(e.Location))return;string key=dragKey;dragKey=null;objects.DoDragDrop(key,DragDropEffects.Move);dropIndex=-1;objects.Invalidate();};
            objects.DragOver+=(s,e)=>{var p=objects.PointToClient(new Point(e.X,e.Y));dropIndex=objects.IndexFromPoint(p);var row=dropIndex<0?null:objects.Items[dropIndex] as MapRow;dropAfter=row!=null&&p.Y>objects.GetItemRectangle(dropIndex).Top+objects.ItemHeight/2;e.Effect=!busy&&!dirty&&!freezeDirty&&e.Data.GetDataPresent(typeof(string))&&row!=null&&MapOrder.IsMarker(row)?DragDropEffects.Move:DragDropEffects.None;if(e.Effect==DragDropEffects.None)dropIndex=-1;else if(p.Y<objects.ItemHeight&&objects.TopIndex>0)objects.TopIndex--;else if(p.Y>objects.Height-objects.ItemHeight&&objects.TopIndex<objects.Items.Count-1)objects.TopIndex++;objects.Invalidate();};
            objects.DragLeave+=(s,e)=>{dropIndex=-1;objects.Invalidate();};
            objects.DragDrop+=async(s,e)=>{int at=dropIndex;bool after=dropAfter;dropIndex=-1;objects.Invalidate();if(at<0||at>=objects.Items.Count)return;await Reorder(e.Data.GetData(typeof(string)) as string,((MapRow)objects.Items[at]).Key,after);};
            objects.DrawItem+=(s,e)=>{if(e.Index!=dropIndex)return;using(var pen=new Pen(EditorTheme.Amber,2)){int y=dropAfter?e.Bounds.Bottom-1:e.Bounds.Top+1;e.Graphics.DrawLine(pen,e.Bounds.Left,y,e.Bounds.Right,y);}};
            var help=new EditorLabel{AutoSize=true,MaximumSize=new Size(210,0),Text="Hover here for map controls",Padding=new Padding(4,8,4,4)};
            mapHelp.SetToolTip(help,"Wheel: zoom\nRight / middle drag: pan\nClick: place / select vertex or start point\nDrag vertex / start point: move it\nShift + drag: move shape\nCtrl + click edge: add vertex\nCtrl + click start points: select several\nDelete: remove selected vertex / start points\nEnter / double click: finish shape\nEsc: stop drawing / placing points\n\nNew markers go to tvtLobby_Markers; zones go to tvtLobby_Zones. Apply changes, then Save world.");
            search.Dock=DockStyle.Fill;search.TextChanged+=(s,e)=>FilterObjects();
            left.Controls.Add(create,0,0);left.Controls.Add(search,0,1);left.Controls.Add(objects,0,2);left.Controls.Add(orderTools,0,3);left.Controls.Add(help,0,4);body.Controls.Add(left,0,0);
            canvas.Dock=DockStyle.Fill;canvas.Changed+=()=>{dirty=true;Text="tvtLobby | Mission Editor — Map *";SyncGeometry(false);};
            canvas.Picked+=key=>{if(DiscardAllowed(false))SelectMapRow(key);};
            canvas.PositionChanged+=text=>coordinates.Text=text;body.Controls.Add(canvas,1,0);
            var right=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5};
            markerPane=right;
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));right.RowStyles.Add(new RowStyle(SizeType.Percent,80));right.RowStyles.Add(new RowStyle(SizeType.AutoSize));right.RowStyles.Add(new RowStyle(SizeType.Percent,20));right.RowStyles.Add(new RowStyle(SizeType.Absolute,25));
            description.AutoSize=true;description.MaximumSize=new Size(316,0);description.Padding=new Padding(4);description.Text="Choose an object or draw a new one.";
            properties.Dock=DockStyle.Fill;properties.PropertyValueChanged+=(s,e)=>{dirty=true;canvas.Invalidate();};
            properties.MarkerSourceChanged+=()=>{
                if(loading||canvas.Draft==null)return;
                canvas.Drawing=false;canvas.SelectedVertex=-1;ground.Checked=false;
                UpdateMarkerAccess(canvas.Draft);SyncGeometry(true);
                Text="tvtLobby | Mission Editor — Map *";
                status.Text=canvas.Locked?"Marker positioned at its source. Apply to save the link.":"Marker detached. Drag to reposition or Apply to keep this position.";
            };
            properties.FreezeDraftChanged+=settings=>{freezeDraft=settings;freezeDirty=true;Text="tvtLobby | Mission Editor — Map *";};
            properties.FreezeChanged+=async settings=>{freezeDraft=settings;freezeDirty=true;await ApplyDrafts();};
            vertices.Dock=DockStyle.Fill;vertices.AutoGenerateColumns=false;vertices.AllowUserToAddRows=false;vertices.AllowUserToDeleteRows=false;vertices.RowHeadersVisible=false;
            foreach(string axis in new[]{"X","Y","Z"})vertices.Columns.Add(new DataGridViewTextBoxColumn{DataPropertyName=axis,HeaderText=axis,AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill,DefaultCellStyle=new DataGridViewCellStyle{Format="0.000"}});
            vertices.CellValueChanged+=(s,e)=>{
                if(loading||canvas.Locked||canvas.Draft==null)return;
                if(canvas.Circle!=null&&canvas.Circle.Center!=null)canvas.SetRadius(canvas.Circle.Radius);
                dirty=true;canvas.Invalidate();
            };
            vertices.DataError+=(s,e)=>{status.Text="Coordinates must be finite numbers.";e.ThrowException=false;};
            var identity=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false};
            identity.Controls.Add(description);
            shape.Items.AddRange(new[]{"Polygon","Circle"});
            shapeTools.Controls.Add(new EditorLabel{Text="Shape",AutoSize=true,Margin=new Padding(3,7,0,0)});
            shapeTools.Controls.Add(shape);shapeTools.Controls.Add(radiusLabel);shapeTools.Controls.Add(radius);
            warningTools.Controls.Add(new EditorLabel{Text="Warning radius (m)",AutoSize=true,Margin=new Padding(3,7,4,0)});
            warningTools.Controls.Add(warning);
            shapeTools.Visible=warningTools.Visible=false;
            identity.Controls.Add(shapeTools);identity.Controls.Add(warningTools);
            shape.SelectedIndexChanged+=(s,e)=>ChangeShape();
            radius.ValueChanged+=(s,e)=>{if(!loading)canvas.SetRadius((double)radius.Value);};
            radius.Validated+=(s,e)=>{if(!loading&&canvas.Drawing&&canvas.Circle!=null)canvas.SetRadius((double)radius.Value);};
            radius.KeyDown+=(s,e)=>{
                if(e.KeyCode!=Keys.Enter||canvas.Circle==null)return;
                canvas.SetRadius((double)radius.Value);canvas.Focus();e.SuppressKeyPress=true;
            };
            warning.ValueChanged+=(s,e)=>{
                if(loading||canvas.Locked||canvas.Draft==null||canvas.Draft.Kind!="FreezeCircle")return;
                canvas.Draft.WarnRadius=(double)warning.Value;dirty=true;canvas.Invalidate();
            };
            identity.Controls.Add(new EditorLabel {Text="Entity name (blank = automatic)",AutoSize=true});entityName.Width=310;identity.Controls.Add(entityName);
            identity.Controls.Add(layerName);identity.Controls.Add(moveLayer);moveLayer.Click+=async(s,e)=>await Run("layer");
            entityName.TextChanged+=(s,e)=>{if(!loading&&canvas.Draft!=null){canvas.Draft.Name=entityName.Text.Trim();dirty=true;}};
            coordinates.Dock=DockStyle.Fill;right.Controls.Add(identity,0,0);right.Controls.Add(properties,0,1);right.Controls.Add(ground,0,2);right.Controls.Add(vertices,0,3);right.Controls.Add(coordinates,0,4);inspectorHost.Controls.Add(right);inspectorHost.Controls.Add(starts);body.Controls.Add(inspectorHost,2,0);
            frame.Controls.Add(body,0,2);status.Dock=DockStyle.Fill;status.Padding=new Padding(4,6,4,0);frame.Controls.Add(status,0,3);Controls.Add(frame);
            EditorTheme.Apply(this);status.Text="Connecting to Workbench…";UpdateConnection();Shown+=async(s,e)=>await Run("snapshot");
            FormClosing+=(s,e)=>{if(busy){e.Cancel=true;return;}if(!DiscardAllowed())e.Cancel=true;};
            imageTimer.Tick+=async(s,e)=>{if(!busy&&!dirty&&!freezeDirty&&!starts.Dirty&&imageRetries++<5)await Run("snapshot",true);else imageTimer.Stop();};
        }
        private void Button(string title,Func<Task> run)
        {var b=new EditorButton{Text=title,Primary=title=="Apply"};b.Click+=async(s,e)=>await run();tools.Controls.Add(b);}
        private void UpdateConnection()
        {
            bool connected=view!=null&&!busy&&!connectionFailed;body.Enabled=connected;
            foreach(Control button in tools.Controls)button.Enabled=!busy&&(button.Text=="Refresh"||connected);
            UpdateOrderButtons();
        }
        private bool DiscardAllowed(bool includeStarts=true)
        {
            if(!dirty&&!freezeDirty&&(!includeStarts||!starts.Dirty))return true;
            if(MessageBox.Show(this,"Discard the unapplied map changes? Applied edits remain in Workbench and can be undone there.","Map draft",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return false;
            if(includeStarts)starts.Discard();
            dirty=false;freezeDirty=false;freezeDraft=null;if(view!=null)view.FreezeZones=savedFreezeSettings;return true;
        }
        private async Task ApplyDrafts()
        {
            if(starts.Dirty){string error=starts.ValidateDraft();if(error!=null){status.Text=error;return;}}
            if(freezeDirty){string error=freezeDraft.Validate();if(error!=null){status.Text=error;return;}}
            if(dirty && !await Run(canvas.Draft!=null&&String.IsNullOrEmpty(canvas.Draft.Key)?"create":"update"))return;
            if(freezeDirty&&!await Run("freeze"))return;
            if(starts.Dirty&&!await Run("randomstarts"))return;
            status.Text="Applied changes are in Workbench. Save world writes them to disk.";
        }
        private void SyncStartSelection()
        {
            var keys=new HashSet<string>(starts.SelectedIds.Select(id=>"start:"+id));
            if(keys.SetEquals(objects.SelectedItems.Cast<MapRow>().Select(r=>r.Key)))return;
            loading=true;objects.ClearSelected();for(int i=0;i<objects.Items.Count;i++)if(keys.Contains(((MapRow)objects.Items[i]).Key))objects.SetSelected(i,true);loading=false;
        }
        private void ShowMarkers(){starts.Deactivate();starts.Visible=false;markerPane.Visible=true;markerPane.BringToFront();}
        private void RestoreSelection()
        {loading=true;objects.SelectedItem=canvas.Draft==null?null:objects.Items.Cast<MapRow>().FirstOrDefault(r=>r.Key==canvas.Draft.Key);loading=false;}
        private void LoadSelection()
        {var row=objects.SelectedItem as MapRow;ShowMarkers();SetDraft(row==null?null:row.Copy(),false);}
        private void SelectMapRow(string key)
        {
            if(key!=null&&key.StartsWith("start:")){starts.Select(new[]{key.Substring(6)});return;}
            ShowMarkers();
            // Placed groups and vehicles can be picked on the map without being
            // entries in the author-created markers/zones list.
            var row=view==null?null:view.Rows.FirstOrDefault(r=>r.Key==key);
            loading=true;objects.SelectedItem=objects.Items.Cast<MapRow>().FirstOrDefault(r=>r.Key==key);loading=false;
            SetDraft(row==null?null:row.Copy(),false);
        }
        private void FilterObjects(string selectedKey=null)
        {
            if(view==null)return;
            string key=selectedKey??(canvas.Draft==null?"":canvas.Draft.Key);
            loading=true;
            var rows=MapOrder.FrontToBack(view.Rows.Where(r=>r.Kind!="Group"&&r.Kind!="Vehicle")).OrderByDescending(MapOrder.IsMarker).Concat(starts.Rows()).Where(r=>r.ToString().IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            // A bound ListBox follows CurrencyManager's one current row and can
            // collapse Ctrl-selection. Start points need a genuine multi-selection.
            objects.BeginUpdate();objects.Items.Clear();objects.Items.AddRange(rows.Cast<object>().ToArray());objects.SelectedItem=rows.FirstOrDefault(r=>r.Key==key);objects.EndUpdate();
            loading=false;
            if(starts.Active)SyncStartSelection();
            UpdateOrderButtons();
        }
        private void UpdateOrderButtons()
        {
            var selected=objects.SelectedItem as MapRow;
            var rows=objects.Items.Cast<MapRow>().Where(MapOrder.IsMarker).ToList();int index=rows.IndexOf(selected);
            bool editable=selected!=null&&!selected.ReadOnly&&!busy;
            orderUp.Enabled=editable&&index>0;orderDown.Enabled=editable&&index>=0&&index<rows.Count-1;
        }
        private Task MoveOrder(int direction)
        {
            var rows=objects.Items.Cast<MapRow>().Where(MapOrder.IsMarker).ToList();var selected=objects.SelectedItem as MapRow;int index=rows.IndexOf(selected),to=index+direction;
            if(index<0||to<0||to>=rows.Count)return Task.FromResult(false);
            return Reorder(selected.Key,rows[to].Key,direction>0);
        }
        private async Task Reorder(string key,string target,bool after)
        {
            if(busy||view==null||connectionFailed||String.IsNullOrEmpty(key)||key==target)return;
            if(dirty||freezeDirty||starts.Dirty){status.Text="Apply or discard the current draft before changing layer order.";return;}
            var row=view.Rows.FirstOrDefault(r=>r.Key==key);if(row==null||row.ReadOnly)return;
            pendingOrder=MapOrder.Move(view.Rows,key,target,after);
            if(pendingOrder.SequenceEqual(MapOrder.FrontToBack(view.Rows.Where(MapOrder.IsMarker)).Select(r=>r.Key))){pendingOrder=null;return;}
            SelectMapRow(key);try{await Run("reorder");}finally{pendingOrder=null;UpdateOrderButtons();}
        }
        private void ChangeShape()
        {
            var row=canvas.Draft;
            if(loading||canvas.Locked||!MapCircle.Supports(row)||row.Kind=="FreezeCircle")return;
            bool circle=shape.SelectedIndex==1;
            if(circle && row.Points.Count>1 && MapCircle.Read(row)==null &&
               MessageBox.Show(this,"Fit a circle around this contour? This replaces its vertices in the draft.","Change shape",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
            {loading=true;shape.SelectedIndex=0;loading=false;return;}
            canvas.ChangeShape(circle);
            SyncGeometry(true);
            canvas.Focus();
        }
        private void SyncGeometry(bool rebind)
        {
            var row=canvas.Draft;
            var ring=canvas.Circle;
            bool savedLoading=loading;
            loading=true;
            bool native=row!=null&&row.Kind=="FreezeCircle";
            shapeTools.Visible=MapCircle.Supports(row);
            shape.Enabled=!native&&!canvas.Locked;
            shape.SelectedIndex=ring==null?0:1;
            radius.Visible=radiusLabel.Visible=ring!=null;
            radius.Enabled=warning.Enabled=!canvas.Locked;
            warningTools.Visible=native;
            if(ring!=null)
            {
                radius.Maximum=native?5000:100000;
                radius.Value=Math.Max(radius.Minimum,Math.Min(radius.Maximum,(decimal)ring.Radius));
                if(native){warning.Maximum=radius.Value;warning.Value=Math.Max(0,Math.Min(warning.Maximum,(decimal)row.WarnRadius));}
            }
            if(MapCircle.Supports(row)&&!canvas.Locked)
            {
                string hint=ring==null?"Click vertices, then press Enter to finish.":
                    ring.Center==null?"Click the center, then the edge, or enter a radius and click the center.":
                    canvas.Drawing?"Click the edge or enter a radius. Enter accepts the field value. Esc resets the center.":
                    "Drag the center to move or the edge to resize. Coordinates below show the center.";
                if(!canvas.Drawing&&ring==null)hint="Drag vertices to edit. Ctrl + click an edge to add a vertex.";
                description.Text=row.Kind+" · "+(String.IsNullOrEmpty(row.Name)?"New object":row.Name)+"\n"+hint;
            }
            int count=ring!=null?(ring.Center==null?0:1):row==null?0:row.Points.Count;
            if(rebind||vertices.Rows.Count!=count)
            {
                var coordinatesRow=markerPane.RowStyles[3];
                coordinatesRow.SizeType=ring==null?SizeType.Percent:SizeType.Absolute;
                coordinatesRow.Height=ring==null?20:vertices.ColumnHeadersHeight+vertices.RowTemplate.Height+vertices.Margin.Vertical+4;
                List<MapPoint> points=row==null?null:row.Points;
                if(ring!=null)points=ring.Center==null?new List<MapPoint>():new List<MapPoint>{ring.Center};
                vertices.DataSource=points==null?null:new System.ComponentModel.BindingList<MapPoint>(points);
            }
            loading=savedLoading;
            vertices.Refresh();
        }
        private bool CanEditLinkedIcon(MapRow row)
        {
            return row!=null&&row.Kind=="Icon"&&!row.ReadOnly&&view!=null&&view.MarkerSourceVersion==1;
        }
        private void UpdateMarkerAccess(MapRow row)
        {
            canvas.Locked=row!=null&&(row.ReadOnly||!String.IsNullOrEmpty(row.Source));
            properties.Enabled=!canvas.Locked||CanEditLinkedIcon(row)||(row!=null&&row.Kind=="Group");
            vertices.ReadOnly=canvas.Locked;ground.Enabled=!canvas.Locked;
            description.Text=row==null?"Choose an object or draw a new one.":row.Kind+" · "+(String.IsNullOrEmpty(row.Name)?"New object":row.Name)+"\n"+
                (row.Kind=="Group"||row.Kind=="Vehicle"?"Placed object. Select in World Editor to edit its position.":
                canvas.Locked&&CanEditLinkedIcon(row)?"Position linked to "+row.Source+". Select None to move the marker manually.":
                canvas.Locked?"Inherited / locked layer or linked geometry: edit its source in Workbench.":"Appearance updates directly on this map. Player preview filters the initial visibility by phase and faction.");
        }
        private void SetDraft(MapRow row,bool drawing)
        {
            loading=true;canvas.Draft=row;canvas.Drawing=drawing;canvas.SelectedVertex=-1;dirty=drawing;
            properties.ShowRow(row,view,assets);
            ground.Checked=drawing;UpdateMarkerAccess(row);
            entityName.Text=row==null?"":row.Name;entityName.ReadOnly=row==null||!String.IsNullOrEmpty(row.Key);
            string targetLayer=row==null?"":MapRow.DefaultLayer(row.Kind);
            layerName.Text=row==null?"":String.IsNullOrEmpty(row.Key)?"Create in: "+targetLayer:"Layer: "+row.Layer;
            moveLayer.Text="Move to "+targetLayer;
            moveLayer.Visible=row!=null&&!String.IsNullOrEmpty(row.Key)&&row.CanMoveLayer&&!String.IsNullOrEmpty(targetLayer)&&row.Layer!=targetLayer;
            canvas.LoadShape();
            SyncGeometry(true);
            Text="tvtLobby | Mission Editor — Map"+(dirty||freezeDirty||starts.Dirty?" *":"");loading=false;UpdateOrderButtons();canvas.Invalidate();
        }
        private void New(string kind)
        {
            if(busy||view==null||!DiscardAllowed(false))return;
            ShowMarkers();
            loading=true;objects.ClearSelected();loading=false;
            var row=new MapRow{Kind=kind,Title="New "+kind,Enabled=kind!="Boundary"};
            if(MapOrder.IsMarker(row))row.Style=new MapStyle{ZOrder=view.Rows.Select(MapOrder.Value).DefaultIfEmpty(0).Max()+1,Tint=view.Colors.Count>0?view.Colors[0]:"1 1 1 1",LabelColor=view.Colors.Count>0?view.Colors[0]:"1 1 1 1"};
            SetDraft(row,true);
            status.Text=(kind=="FreezeCircle"?"Click the center and edge, then Apply.":MapCircle.Supports(row)?"Choose Polygon or Circle under Shape, draw on the map, then Apply.":"Click to draw "+kind+". Finish with Enter, then Apply.")+" Destination: "+MapRow.DefaultLayer(kind)+".";canvas.Focus();
        }
        private string ValidateDraft()
        {
            var row=canvas.Draft;if(row==null)return "Choose or draw an object first.";
            if(canvas.Locked&&!CanEditLinkedIcon(row))return "This object is read only here.";
            if(row.Kind=="Icon"&&!String.IsNullOrEmpty(row.Source)&&(view.MarkerSources==null||!view.MarkerSources.Any(o=>o.Name==row.Source)))
                return "Missing marker source. Choose another entity or select None.";
            if(canvas.Circle!=null&&canvas.Circle.Center==null)return "Click the map to place the circle center.";
            if(canvas.Circle!=null&&canvas.Drawing)return "Click the circle edge or press Enter on the map to accept the displayed radius.";
            if(row.Kind=="FreezeCircle"&&(!(row.Radius>=1&&row.Radius<=5000&&row.WarnRadius>=0&&row.WarnRadius<=row.Radius)))return "Use an outer radius of 1–5000m and a warning radius between 0 and the outer radius.";
            if(row.Points.Any(p=>Double.IsNaN(p.X)||Double.IsInfinity(p.X)||Double.IsNaN(p.Y)||Double.IsInfinity(p.Y)||Double.IsNaN(p.Z)||Double.IsInfinity(p.Z)))return "Coordinates must be finite.";
            if(row.Audience==4&&(row.Subjects==null||row.Subjects.Count==0))return "Select at least one faction or alliance for the audience.";
            return null;
        }
        private async Task<bool> Run(string operation,bool background=false)
        {
            if(busy)return false;
            if(!background&&(operation=="snapshot"||operation=="undo"||operation=="redo")&&!DiscardAllowed())return false;
            vertices.EndEdit();properties.Refresh();
            if(operation=="create"||operation=="update"){string error=ValidateDraft();if(error!=null){status.Text=error;return false;}}
            if(operation!="snapshot"&&view==null){status.Text="Refresh to connect first.";return false;}
            if((operation=="select"||operation=="layer")&&(canvas.Draft==null||String.IsNullOrEmpty(canvas.Draft.Key))){status.Text="Apply the object first.";return false;}
            if((operation=="select"||operation=="layer")&&(dirty||freezeDirty)){status.Text="Apply or discard the draft before working with its saved object in Workbench.";return false;}
            if(operation=="save"&&(dirty||freezeDirty||starts.Dirty)){status.Text="Apply or discard your map draft before saving the world.";return false;}
            if(operation=="randomstarts"){string error=starts.ValidateDraft();if(error!=null){status.Text=error;return false;}}
            if(operation=="selectstarts"&&(starts.Dirty||!starts.SelectedIds.Any())){status.Text="Apply your points, then select the ones to reveal in World Editor.";return false;}
            var request=new Dictionary<string,object>{{"APIFunc","tvtLobby_MissionMapBridge"},{"Token",session.Token},{"Operation",operation},
                {"ExpectedWorld",view==null?"":view.WorldPath},{"ViewRevision",view==null?"":view.ViewRevision},
                {"Key",canvas.Draft==null?"":canvas.Draft.Key},{"Ground",ground.Checked}};
            if(operation=="create"||operation=="update")request["Row"]=canvas.Draft;
            if(operation=="freeze")request["FreezeZones"]=freezeDraft;
            if(operation=="reorder")request["Order"]=pendingOrder;
            bool simulate=operation=="dynamicpreview"||operation=="dynamicvalidate";
            if(operation=="randomstarts"||simulate){request["RandomStarts"]=starts.Data.Copy();request["DynamicVersion"]=DynamicSettings.EditorVersion;}
            if(operation=="selectstarts")request["StartPointIds"]=starts.SelectedIds.ToArray();
            busy=true;UpdateConnection();
            status.Text=simulate?"Checking locations in Workbench…":operation=="snapshot"?"Reading map and world objects from Workbench…":"Applying map action in Workbench…";
            try
            {
                var json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
                // A full-terrain snapshot can exceed the short general-editor timeout.
                // Keep waiting bounded, without retrying a mutation automatically.
                if(simulate&&topology!=null)request["PreviewRoads"]=topology.PreviewRoads(starts.Data);
                MapReply reply=await Task.Run(()=>MapWire.Read(WorkbenchClient.Call(session.Port,request,simulate?90000:operation=="randomstarts"?30000:15000)));
                if(IsDisposed)return false;
                if(reply==null||!reply.Ok){if(simulate)starts.ShowDynamicPreview(reply??new MapReply{Message="No response from Workbench."});connectionFailed=reply==null||reply.Code=="NO_SESSION"||reply.Code=="WORLD_CHANGED"||reply.Code=="INCOMPATIBLE_EDITOR";status.Text=reply==null?"Empty map response.":reply.Message+" ["+reply.Code+"]";return false;}
                if(simulate){starts.ShowDynamicPreview(reply);status.Text=reply.Message;return true;}
                if(assets==null||view==null||view.WorldPath!=reply.WorldPath){if(assets!=null)assets.Dispose();assets=new MapAssets(reply);if(topology!=null)topology.Dispose();topology=null;canvas.Topology=null;topologyResource=null;}
                status.Text="Loading map symbols…";
                await Task.Run(()=>assets.Preload(reply));
                if(IsDisposed)return false;
                if(!String.IsNullOrEmpty(reply.Background)||!String.IsNullOrEmpty(reply.BackgroundResource))
                {
                    status.Text="Loading terrain image…";
                    try{reply.Background=await Task.Run(()=>MapTexture.DecodeReply(reply));reply.BackgroundStatus="Terrain map loaded";}
                    catch(Exception error){reply.Background="";reply.BackgroundStatus=error.Message+" Coordinate grid is available.";}
                }
                if(IsDisposed)return false;
                if(topologyResource!=reply.GeometryResource||topology==null)
                {
                    status.Text="Loading roads, buildings and walls…";
                    try
                    {
                        MapTopology next=await Task.Run(()=>MapTopology.Load(reply,assets));
                        if(IsDisposed){if(next!=null)next.Dispose();return false;}
                        if(topology!=null)topology.Dispose();topology=next;
                        topologyStatus=next==null?"Map geometry is not configured in this world.":next.Summary;
                    }
                    catch(Exception error){if(topology!=null)topology.Dispose();topology=null;topologyStatus="Map details unavailable: "+error.Message;}
                    topologyResource=reply.GeometryResource;
                }
                if(IsDisposed)return false;
                savedFreezeSettings=reply.FreezeZones;
                if(operation=="freeze"){freezeDirty=false;freezeDraft=null;}
                if(freezeDirty)reply.FreezeZones=freezeDraft;
                bool first=view==null||view.WorldPath!=reply.WorldPath;
                string key=String.IsNullOrEmpty(reply.SelectedKey)?canvas.Draft==null?"":canvas.Draft.Key:reply.SelectedKey;
                view=reply;connectionFailed=false;
                starts.SetScene(reply,first||operation=="randomstarts");
                canvas.Assets=assets;canvas.Topology=topology;canvas.SetScene(reply,first);FilterObjects(key);
                string selectedFaction=canvas.FactionFilter;factionFilter.Items.Clear();factionFilter.Items.Add("All / unassigned");if(reply.Forces!=null)factionFilter.Items.AddRange(reply.Forces.Factions.Cast<object>().ToArray());factionFilter.SelectedItem=reply.Forces==null?null:reply.Forces.Factions.FirstOrDefault(f=>f.Key==selectedFaction);if(factionFilter.SelectedIndex<0)factionFilter.SelectedIndex=0;
                if(starts.Active){SyncStartSelection();Text="tvtLobby | Mission Editor — Map"+(dirty||freezeDirty||starts.Dirty?" *":"");}else SelectMapRow(key);
                status.Text=(reply.Message??"")+"\n"+reply.WorldPath+" · "+reply.BackgroundStatus+" · "+topologyStatus;
                if(String.IsNullOrEmpty(reply.Background)&&reply.BackgroundStatus=="Preparing terrain image"&&imageRetries<5)imageTimer.Start();else imageTimer.Stop();
                return true;
            }
            catch(Exception error){status.Text=error.Message;connectionFailed=true;return false;}
            finally{busy=false;if(!IsDisposed)UpdateConnection();}
        }
        protected override void Dispose(bool disposing){if(disposing){imageTimer.Dispose();mapHelp.Dispose();if(assets!=null)assets.Dispose();if(topology!=null)topology.Dispose();}base.Dispose(disposing);}
    }
}
