using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;

partial class Manager {
    readonly TabControl tabs=new TabControl{Name="vms",Dock=DockStyle.Fill};
    readonly Timer frames=new Timer{Interval=200};
    void BuildTabs(Control machines){
        var main=new TabPage("Instances"){BackColor=Redwood.Page,AutoScroll=true};
        main.Controls.Add(machines);tabs.TabPages.Add(main);pages.Controls.Add(tabs);
        frames.Tick+=(s,e)=>{
            for(int i=tabs.TabCount-1;i>0;i--){
                var tab=tabs.TabPages[i];
                var vm=(Machine)tab.Tag;
                if(!vm.Running){CloseConsole(tab);continue;}
                string caption=vm.Name+"   •   "+vm.State;
                if(tab.Text!=caption)tab.Text=caption;
                if(tab==tabs.SelectedTab&&tabs.Visible&&WindowState!=FormWindowState.Minimized)
                    {var view=(ScreenView)tab.Controls["screen"];view.RefreshFrame();if(view.HasImage)ConsoleSeen(vm);}
            }
        };
        frames.Start();Disposed+=(s,e)=>frames.Dispose();
    }
    void CloseConsole(TabPage tab){
        if(tabs.SelectedTab==tab)tabs.SelectedIndex=0;
        tabs.TabPages.Remove(tab);tab.Dispose();
    }
    void OpenConsole(Machine vm){
        if(!vm.Running)throw new Exception("Start the instance first.");
        foreach(TabPage page in tabs.TabPages)if(page.Tag==vm){tabs.SelectedTab=page;return;}
        var tab=new TabPage(vm.Name+"   •   "+vm.State){Tag=vm,BackColor=Redwood.Page};
        var bar=Row();bar.Dock=DockStyle.Top;
        var view=new ScreenView(vm);
        Add(bar,"Instances",()=>tabs.SelectedIndex=0);
        Add(bar,"Close tab",()=>CloseConsole(tab));
        Add(bar,"Send Esc",()=>view.Key("esc",true,false));
        var hint=new Label{AutoSize=true,Margin=new Padding(8,10,0,0)};
        bar.Controls.Add(hint);
        Action help=()=>hint.Text=view.Focused?"Press Esc to release the keyboard":"Click the screen to type";
        view.GotFocus+=(s,e)=>help();view.LostFocus+=(s,e)=>help();help();
        tab.Controls.Add(view);tab.Controls.Add(bar);
        tabs.TabPages.Add(tab);tabs.SelectedTab=tab;
    }
    sealed class ScreenView:Control {
        readonly Machine vm;
        Bitmap image;
        public bool HasImage {get{return image!=null;}}
        readonly HashSet<string> held=new HashSet<string>();
        public ScreenView(Machine machine){
            vm=machine;Name="screen";Dock=DockStyle.Fill;BackColor=Color.Black;
            DoubleBuffered=true;ResizeRedraw=true;TabStop=false;
            MouseDown+=(s,e)=>{Capture=false;Focus();};
            LostFocus+=(s,e)=>ReleaseKeys();
            VisibleChanged+=(s,e)=>{if(!Visible)ReleaseKeys();};
        }
        protected override void Dispose(bool disposing){
            if(disposing){ReleaseKeys();if(image!=null)image.Dispose();image=null;}
            base.Dispose(disposing);
        }
        public void RefreshFrame(){
            if(!vm.Ready||vm.Frame==1)return;
            if(vm.Frame<0){Invalidate();return;}
            if(vm.Frame==2){
                string path=Path.Combine(vm.Dir,"preview.png");
                try{
                    using(var src=Image.FromFile(path)){
                        var next=new Bitmap(src);
                        if(image!=null)image.Dispose();
                        image=next;
                    }
                    File.Delete(path);Invalidate();
                }catch(Exception ex){vm.Error=ex.Message;vm.Frame=-1;Invalidate();return;}
            }
            vm.Frame=1;
            vm.ConsoleCommand("{\"execute\":\"screendump\",\"arguments\":{\"filename\":\"preview.png\",\"format\":\"png\"},\"id\":\"frame\"}");
        }
        protected override void OnPaint(PaintEventArgs e){
            if(image==null||vm.Frame<0){
                e.Graphics.DrawString(vm.Frame<0?"No display. Check the instance details.":"Starting…",Font,Brushes.White,20,20);return;
            }
            double scale=Math.Min((double)Width/image.Width,(double)Height/image.Height);
            int w=(int)(image.Width*scale),h=(int)(image.Height*scale);
            e.Graphics.DrawImage(image,(Width-w)/2,(Height-h)/2,w,h);
        }
        static string Code(Keys k){
            if(k>=Keys.A&&k<=Keys.Z)return k.ToString().ToLowerInvariant();
            if(k>=Keys.D0&&k<=Keys.D9)return (k-Keys.D0).ToString();
            if(k>=Keys.F1&&k<=Keys.F12)return k.ToString().ToLowerInvariant();
            if(k>=Keys.NumPad0&&k<=Keys.NumPad9)return "kp_"+(k-Keys.NumPad0);
            switch(k){
                case Keys.Enter:return "ret";case Keys.Space:return "spc";case Keys.Back:return "backspace";
                case Keys.ShiftKey:return "shift";case Keys.ControlKey:return "ctrl";
                case Keys.PageUp:return "pgup";case Keys.PageDown:return "pgdn";
                case Keys.Tab:case Keys.Up:case Keys.Down:case Keys.Left:case Keys.Right:
                case Keys.Home:case Keys.End:case Keys.Delete:case Keys.Insert:return k.ToString().ToLowerInvariant();
                case Keys.OemMinus:return "minus";case Keys.Oemplus:return "equal";
                case Keys.OemPeriod:return "dot";case Keys.Oemcomma:return "comma";
                case Keys.Oem1:return "semicolon";case Keys.Oem2:return "slash";case Keys.Oem3:return "grave_accent";
                case Keys.Oem4:return "bracket_left";case Keys.Oem5:return "backslash";
                case Keys.Oem6:return "bracket_right";case Keys.Oem7:return "apostrophe";
                default:return null;
            }
        }
        protected override bool IsInputKey(Keys k){
            if((k&Keys.Alt)!=0||k==(Keys.Control|Keys.Tab))return false;
            return (k&Keys.KeyCode)==Keys.Escape||Code(k&Keys.KeyCode)!=null||base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e){
            if(e.KeyCode==Keys.Escape){Parent.Parent.Focus();e.Handled=true;return;}
            string key=Code(e.KeyCode);
            if(key!=null&&!e.Alt){Key(key,true,true);e.Handled=true;}
        }
        protected override void OnKeyUp(KeyEventArgs e){
            string key=Code(e.KeyCode);
            if(key!=null)Key(key,false,true);
        }
        void ReleaseKeys(){foreach(string key in held.ToArray())Key(key,false,true);}
        public void Key(string key,bool down,bool track){
            if(track&&!(down?held.Add(key):held.Remove(key)))return;
            vm.ConsoleCommand("{\"execute\":\"input-send-event\",\"arguments\":{\"events\":[{\"type\":\"key\",\"data\":{\"down\":"+(down?"true":"false")+",\"key\":{\"type\":\"qcode\",\"data\":\""+key+"\"}}}]}}");
            if(!track&&down)Key(key,false,false);
        }
    }
}
