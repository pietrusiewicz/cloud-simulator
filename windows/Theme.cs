using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

static class Redwood {
    static readonly string path=Path.Combine(Path.GetDirectoryName(Machine.Root),"theme.txt");
    static bool Load(){
        try{return File.ReadAllText(path).Trim()=="KP Dark";}
        catch(IOException){return false;}
        catch(UnauthorizedAccessException){return false;}
    }
    static bool dark=Load();
    static Color[] Palette(string values){
        return Array.ConvertAll(values.Split(new char[]{' '}),s=>ColorTranslator.FromHtml("#"+s));
    }
    static readonly Color[] light=Palette("172E40 F3F7F9 CFDCE3 246641 006B77 B33633 526674 FDFEFF DCEFF0 203D52 006975 F5FFFF 005463");
    static readonly Color[] night=Palette("E8F3F8 101E2B 425869 92D8AB 70DCD6 FFA499 B3C7D3 192E40 244A55 203D52 F2A378 201919 F8BD99");
    static Color[] Current {get{return dark?night:light;}}
    internal static Color Ink {get{return Current[0];}}
    internal static Color Page {get{return Current[1];}}
    internal static Color Line {get{return Current[2];}}
    internal static Color Green {get{return Current[3];}}
    internal static Color Link {get{return Current[4];}}
    internal static Color Red {get{return Current[5];}}
    internal static Color Muted {get{return Current[6];}}
    internal static Color Surface {get{return Current[7];}}
    internal static Color Active {get{return Current[8];}}
    internal static Color Header {get{return Current[9];}}
    internal static Color Accent {get{return Current[10];}}
    internal static Color OnAccent {get{return Current[11];}}
    internal static string Name {get{return dark?"KP Dark":"KP Light";}}
    internal static void Style(Button b,bool primary){
        b.UseVisualStyleBackColor=false;
        b.BackColor=primary?Accent:Surface;b.ForeColor=primary?OnAccent:Ink;
        b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=primary?Accent:Line;
        b.FlatAppearance.MouseOverBackColor=primary?Current[12]:Active;
        b.FlatAppearance.MouseDownBackColor=b.FlatAppearance.MouseOverBackColor;
    }
    static void Highlight(ListView view){
        foreach(ListViewItem item in view.Items){
            var background=item.Selected?Active:Surface;
            foreach(ListViewItem.ListViewSubItem cell in item.SubItems)
                if(cell.BackColor!=background)cell.BackColor=background;
        }
    }
    internal static void Inputs(Control c){
        var view=c as ListView;
        if(view!=null&&!view.HideSelection){
            // Keep the selected row legible when focus moves to an action button.
            view.HideSelection=true;
            view.SelectedIndexChanged+=(s,e)=>Highlight(view);
            Highlight(view);
        }
        if(c is ListView||c is TextBoxBase||c is ComboBox||c is NumericUpDown){
            c.BackColor=Surface;c.ForeColor=Ink;
            return;
        }
        foreach(Control child in c.Controls)Inputs(child);
    }
    static Color ConvertColor(Color color,Color[] old){
        int index=Array.IndexOf(old,color);
        return index<0?color:Current[index];
    }
    static void PaintTree(Control c,Color[] old){
        // Visit children before changing inherited colours on their parents.
        foreach(Control child in c.Controls)PaintTree(child,old);
        if(c is TabControl||c is ProgressBar)return;
        c.BackColor=ConvertColor(c.BackColor,old);
        c.ForeColor=ConvertColor(c.ForeColor,old);
        var view=c as ListView;
        if(view!=null)Highlight(view);
        var b=c as Button;
        if(b==null)return;
        var flat=b.FlatAppearance;
        flat.BorderColor=ConvertColor(flat.BorderColor,old);
        flat.MouseOverBackColor=ConvertColor(flat.MouseOverBackColor,old);
        flat.MouseDownBackColor=flat.MouseOverBackColor;
    }
    internal static void Toggle(Form form){
        var old=Current;
        dark=!dark;
        PaintTree(form,old);
        form.Invalidate(true);
        try{File.WriteAllText(path,Name);}
        catch(IOException){SaveWarning(form);}
        catch(UnauthorizedAccessException){SaveWarning(form);}
    }
    static void SaveWarning(Form form){MessageBox.Show(form,"Could not save the theme. This change only applies until you close the app.");}
}

partial class Manager {
    Button pickerTheme,sidebarTheme;
    Button ThemeButton(Control parent){
        var button=Add(parent,Redwood.Name,()=>{
            Redwood.Toggle(this);
            pickerTheme.Text=sidebarTheme.Text=Redwood.Name;
            RefreshList();
        });
        button.AccessibleDescription="Switch between KP Light and KP Dark";
        return button;
    }
}
