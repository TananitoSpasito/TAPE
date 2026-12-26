using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Collections.Generic;

public static class Artwork {
    static Typeface font=new Typeface(new FontFamily("Consolas"),FontStyles.Normal,FontWeights.Bold,FontStretches.Normal);
    static Brush Paint(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
    public static BitmapSource Scene(Color accent,Color bg,int seed){
        var dv=new DrawingVisual();
        using(var dc=dv.RenderOpen()){
            var sky=new LinearGradientBrush(bg,accent,90);
            dc.DrawRectangle(sky,null,new Rect(0,0,700,700));
            var sun=new SolidColorBrush(Colors.White){Opacity=.72};
            dc.DrawEllipse(sun,null,new Point(430-45*seed,246),134,134);
            var rand=new Random(17+seed);
            for(int row=0;row<6;row++){
                var geo=new StreamGeometry();
                using(var g=geo.Open()){
                    g.BeginFigure(new Point(0,700),true,true);
                    for(int x=0;x<=700;x+=5){
                        double y=315+row*54+60*Math.Sin(x*.009+seed+row*2)+20*Math.Sin(x*.024+row*3)+rand.Next(9);
                        g.LineTo(new Point(x,y),true,false);
                    }
                    g.LineTo(new Point(700,700),true,false);
                }
                dc.DrawGeometry(new SolidColorBrush(bg){Opacity=.27+.135*row},null,geo);
            }
        }
        var bmp=new RenderTargetBitmap(700,700,96,96,PixelFormats.Pbgra32);bmp.Render(dv);bmp.Freeze();return bmp;
    }
    public static BitmapSource Create(int seed,BitmapSource photo=null,Color? accent=null,Color? back=null){
        int size=800;
        var dv=new DrawingVisual();
        var rand=new Random(seed);
        using(var dc=dv.RenderOpen()){
            dc.DrawRectangle(back.HasValue?new SolidColorBrush(back.Value):Paint("#09090B"),null,new Rect(0,0,size,size));
            string[] schemes={"#FF6020","#AC96FD","#FFBD51","#64DACC"};
            var color=((SolidColorBrush)Paint(schemes[Math.Abs(seed%4)])).Color;
            var tones=new Brush[32];
            for(int i=0;i<32;i++){
                if(accent.HasValue&&back.HasValue){
                    var a=accent.Value;var b=back.Value;double q=Math.Min(1.0,i/27.0);
                    tones[i]=new SolidColorBrush(Color.FromRgb((byte)(b.R+(a.R-b.R)*q),(byte)(b.G+(a.G-b.G)*q),(byte)(b.B+(a.B-b.B)*q)));continue;
                }
                double m=i/24.0;
                tones[i]=new SolidColorBrush(Color.FromRgb((byte)Math.Min(255,10+color.R*m),(byte)Math.Min(255,9+color.G*m+Math.Max(0,i-24)*11),(byte)Math.Min(255,12+color.B*m+Math.Max(0,i-24)*6)));
            }
            byte[] pixels=null;
            int width=100,height=64;
            if(photo!=null){
                var scaled=new TransformedBitmap(photo,new ScaleTransform((double)width/photo.PixelWidth,(double)height/photo.PixelHeight));
                var fmt=new FormatConvertedBitmap(scaled,PixelFormats.Bgra32,null,0);
                pixels=new byte[width*height*4];
                fmt.CopyPixels(pixels,width*4,0);
            }
            var pen=new Pen(tones[16],1.5);
            string ramp="   .,:;!+*x#%@█";
            double phase=seed*.7;
            double cx=.54+.09*Math.Sin(phase), cy=.365;
            for(int row=0;row<height;row++){
                double y=(row+.5)/height;
                for(int col=0;col<width;col++){
                    double x=(col+.5)/width;
                    double intensity=0;string glyph=" ";
                    double r=rand.NextDouble();
                    if(pixels!=null){
                        int pos=4*(row*width+col);
                        var k=(int)((pixels[pos]*.12+pixels[pos+1]*.61+pixels[pos+2]*.27)/255*14);
                        intensity=.2+.76*k/14.0;glyph=ramp[k].ToString();
                    }else{
                        double d=Math.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy));
                        if(d<.232){
                            double stripe=y>.395&&row%3==0?.33:1;
                            glyph=stripe<1?"=":(r<.18?"#":"█");intensity=(.91+.08*r-.25*(y-.22))*stripe;
                        }else if(r>.968){glyph=r>.998?"+":".";intensity=.35+.55*rand.NextDouble();}
                        else if(d<.35&&r>(d-.22)*6.8){glyph=".";intensity=.26;}
                        for(int j=0;j<5;j++){
                            double h=.47+j*.066-.24*Math.Abs(x-.5)
                                +.055*Math.Sin(x*12+j*13+phase)+.032*Math.Cos(x*27+2*j+phase)
                                +.018*Math.Sin(x*58+5*j)+.009*Math.Cos(x*93+j+phase)+r*.012;
                            if(y<h)continue;
                            double l=(.95-j*.113)*Math.Exp(-(y-h)*16);
                            double wave=Math.Sin(x*140+y*88+j)+Math.Sin(x*67-y*100);
                            intensity=l*(.86+.26*r)+.05;
                            glyph=y-h<.018?(wave>0?"/":"\\"):ramp[(int)Math.Max(0,Math.Min(13,(l*13+wave*1.4+r*3)))].ToString();
                        }
                        if(y>.79){
                            double glint=Math.Max(0,.22-Math.Abs(x-cx)*.86)*3.9;
                            intensity=(glint+.09)*(.23+r*.86)*(1-(y-.79)*3.4);
                            glyph=(r<.41?" ":(r<.8?"-":"="));
                        }
                    }
                    if(glyph==" "||intensity<.082)continue;
                    var text=new FormattedText(glyph,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,14,tones[Math.Min(31,(int)(intensity*31))],1.0);
                    dc.DrawText(text,new Point(col*8,row*12.5-2));
                }
            }
            foreach(int x in new[]{26,774})foreach(int y in new[]{26,774}){
                dc.DrawLine(pen,new Point(x-9,y),new Point(x+9,y));dc.DrawLine(pen,new Point(x,y-9),new Point(x,y+9));
            }
        }
        var bmp=new RenderTargetBitmap(size,size,96,96,PixelFormats.Pbgra32);bmp.Render(dv);bmp.Freeze();return bmp;
    }
    public static void Save(Song t,int seed){
        var jpg=new JpegBitmapEncoder{QualityLevel=96};jpg.Frames.Add(BitmapFrame.Create(Create(seed)));
        t.Image=t.Id+".jpg";using(var f=File.Create(Path.Combine(Lib.Covers,t.Image)))jpg.Save(f);
    }
}
