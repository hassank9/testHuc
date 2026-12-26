using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace HucDoc;
public static class PhotoEditor
{
    public static BitmapSource Decode(byte[] bytes)
    {
        using var ms=new MemoryStream(bytes);
        var frame=BitmapDecoder.Create(ms,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];frame.Freeze();return frame;
    }
    public static byte[]? Edit(byte[] bytes)
    {
        BitmapSource original=Decode(bytes);BitmapSource rotated=original;
        var w=Ui.Dialog("ضبط الصورة الشخصية",720,740);
        var p=new StackPanel();var thumb=new Image{Height=320,Stretch=Stretch.Uniform,Source=original};
        p.Children.Add(thumb);
        var controls=new WrapPanel();p.Children.Add(controls);
        var sliders=new List<Slider>(); 
        foreach(string label in new[]{"يمين","يسار","أعلى","أسفل"}){
            var panel=new StackPanel{Width=140,Margin=new Thickness(5)};
            panel.Children.Add(Ui.Text("قص "+label+" (%)"));
            var slider=new Slider{Minimum=0,Maximum=45,TickFrequency=1,IsSnapToTickEnabled=true};panel.Children.Add(slider);controls.Children.Add(panel);sliders.Add(slider);
        }
        BitmapSource Crop()
        {
            int width=rotated.PixelWidth,height=rotated.PixelHeight;
            int l=(int)(width*sliders[1].Value/100),r=(int)(width*sliders[0].Value/100),t=(int)(height*sliders[2].Value/100),b=(int)(height*sliders[3].Value/100);
            return new CroppedBitmap(rotated,new Int32Rect(l,t,width-l-r,height-t-b));
        }
        void Refresh()=>thumb.Source=Crop();
        foreach(var s in sliders)s.ValueChanged+=(_,_)=>Refresh();
        var actions=Ui.Row();p.Children.Add(actions);
        void Rotate(double angle){rotated=new TransformedBitmap(rotated,new RotateTransform(angle));foreach(var s in sliders)s.Value=0;Refresh();}
        actions.Children.Add(Ui.Button("تدوير 90°",()=>Rotate(90)));
        actions.Children.Add(Ui.Button("تدوير -90°",()=>Rotate(-90)));
        actions.Children.Add(Ui.Button("إعادة الأصل",()=>{rotated=original;foreach(var s in sliders)s.Value=0;Refresh();}));
        byte[]? result=null;
        Ui.SetDialog(w,p,"اعتماد الصورة",()=>{var enc=new JpegBitmapEncoder{QualityLevel=94};enc.Frames.Add(BitmapFrame.Create(Crop()));using var ms=new MemoryStream();enc.Save(ms);result=ms.ToArray();ImageValue.Validate(result);});
        return w.ShowDialog()==true?result:null;
    }
}
