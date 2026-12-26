using System.IO;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace HucDoc;
public static class ScanPdf
{
    public static byte[] Build(IReadOnlyList<byte[]> images)
    {
        if(images.Count==0||images.Count>40)throw new ArgumentException("عدد صفحات المسح غير صالح.");
        using var output=new MemoryStream();
        void Text(string s)=>output.Write(Encoding.ASCII.GetBytes(s));
        var offsets=new List<long>{0};
        void Obj(int id,string value){if(id!=offsets.Count)throw new InvalidOperationException();offsets.Add(output.Position);Text($"{id} 0 obj\n{value}\nendobj\n");}
        void Stream(int id,string props,byte[] bytes){if(id!=offsets.Count)throw new InvalidOperationException();offsets.Add(output.Position);Text($"{id} 0 obj\n<< {props} /Length {bytes.Length} >>\nstream\n");output.Write(bytes);Text("\nendstream\nendobj\n");}
        Text("%PDF-1.4\n");
        Obj(1,"<< /Type /Catalog /Pages 2 0 R >>");
        Obj(2,$"<< /Type /Pages /Count {images.Count} /Kids [{string.Join(" ",Enumerable.Range(0,images.Count).Select(i=>$"{3+i*3} 0 R"))}] >>");
        for(int i=0;i<images.Count;i++){
            var bmp=PhotoEditor.Decode(images[i]);
            var rgb=new FormatConvertedBitmap(bmp,PixelFormats.Rgb24,null,0);
            var enc=new JpegBitmapEncoder{QualityLevel=88};enc.Frames.Add(BitmapFrame.Create(rgb));using var jpg=new MemoryStream();enc.Save(jpg);
            int id=3+i*3;
            bool landscape=rgb.PixelWidth>rgb.PixelHeight;int pw=landscape?842:595,ph=landscape?595:842;
            double factor=Math.Min((pw-24)/(double)rgb.PixelWidth,(ph-24)/(double)rgb.PixelHeight);
            double w=rgb.PixelWidth*factor,h=rgb.PixelHeight*factor;
            string N(double x)=>x.ToString("0.###",System.Globalization.CultureInfo.InvariantCulture);
            Obj(id,$"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pw} {ph}] /Resources << /XObject << /Im0 {id+1} 0 R >> >> /Contents {id+2} 0 R >>");
            Stream(id+1,$"/Type /XObject /Subtype /Image /Width {rgb.PixelWidth} /Height {rgb.PixelHeight} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode",jpg.ToArray());
            Stream(id+2,"",Encoding.ASCII.GetBytes($"q\n{N(w)} 0 0 {N(h)} {N((pw-w)/2)} {N((ph-h)/2)} cm\n/Im0 Do\nQ\n"));
            if(output.Length>25*1024*1024)throw new ArgumentException("حجم PDF يتجاوز 25 MB.");
        }
        long xref=output.Position;Text($"xref\n0 {offsets.Count}\n0000000000 65535 f \n");
        foreach(var offset in offsets.Skip(1))Text(offset.ToString("D10",System.Globalization.CultureInfo.InvariantCulture)+" 00000 n \n");
        Text($"trailer\n<< /Size {offsets.Count} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");return output.ToArray();
    }
}
