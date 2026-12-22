using static System.MathF;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;
namespace Christmas;

sealed partial class Card
{
    static readonly Mesh3D[] Wrapping=Enumerable.Range(0,4).Select(_=>Mesh3D.Cuboid(1,1,1)).ToArray();
    static readonly Mesh3D Ribbon=Mesh3D.Cuboid(1,1,1);

    // .NET bauble: place, size and turn that brings its lettering toward camera side of tree.
    static readonly V NetBall=new(.3f,2.2f,1.44f);
    const float NetSize=.17f,NetTurn=.42f;
    M netTag;

    // ".NET" in round-capped strokes on .NET purple: no font needed on any head.
    // Bauble map wraps around sphere, so lettering repeats on both sides.
    static Texture3D NetTexture(bool bauble)
    {
        int w=bauble?512:256,h=bauble?256:128;
        using var bitmap=new SKBitmap(w,h);
        using var c=new SKCanvas(bitmap);
        c.Clear(new SKColor(81,43,212));
        using var ink=new SKPaint{
            IsAntialias=true,
            Style=SKPaintStyle.Stroke,
            StrokeCap=SKStrokeCap.Round,
            StrokeJoin=SKStrokeJoin.Round,
            Color=SKColors.White
        };

        void Word(float left,float top,float size)
        {
            float wide=size*.62f,gap=size*.26f,x=left;
            ink.StrokeWidth=size*.17f;
            c.DrawPoint(x,top+size,ink);
            x+=gap;
            c.DrawPoints(SKPointMode.Polygon,[new(x,top+size),new(x,top),new(x+wide,top+size),new(x+wide,top)],ink);
            x+=wide+gap;
            c.DrawPoints(SKPointMode.Polygon,[new(x+wide,top),new(x,top),new(x,top+size),new(x+wide,top+size)],ink);
            c.DrawLine(x,top+size/2,x+wide*.82f,top+size/2,ink);
            x+=wide+gap;
            c.DrawLine(x,top,x+wide,top,ink);
            c.DrawLine(x+wide/2,top,x+wide/2,top+size,ink);
        }

        if(bauble){
            Word(w*.25f-78,h/2-28,56);
            Word(w*.75f-78,h/2-28,56);
        }
        else Word(w/2-88,h/2-32,64);
        using var image=SKImage.FromBitmap(bitmap);
        return Texture3D.FromImage(image);
    }

    // One map per instanced group, generated only at scene creation.
    static Texture3D GiftTexture(int style)
    {
        const int n=256;
        using var bitmap=new SKBitmap(n,n);
        using var c=new SKCanvas(bitmap);
        using var ink=new SKPaint{
            IsAntialias=true,
            StrokeCap=SKStrokeCap.Round
        };
        SKColor gold=new(255,214,135);
        if(style<0){
            // Both bands share UV orientation. Highlight runs along warp threads.
            using var satin=SKShader.CreateLinearGradient(new SKPoint(0,0),new SKPoint(n,0),
                [new SKColor(144,61,16),gold,new SKColor(189,96,22),new SKColor(255,225,153),new SKColor(221,133,34),gold,new SKColor(130,51,12)],
                [0,.08f,.17f,.42f,.78f,.92f,1],SKShaderTileMode.Clamp);
            ink.Shader=satin;c.DrawPaint(ink);ink.Shader=null;
            ink.Color=new(255,247,197);ink.StrokeWidth=7;
            foreach(int x in new[]{15,241})c.DrawLine(x,0,x,n,ink);
            ink.Color=new(101,43,12,53);ink.StrokeWidth=1;
            for(int j=0;j<n+10;j+=3)c.DrawLine(0,j,n,j-10,ink);
        }else{
            c.Clear(style switch {0=>new SKColor(94,38,140),1=>new SKColor(192,17,44),
                2=>new SKColor(12,99,85),_=>new SKColor(130,12,38)});
            if(style==3){
                for(int i=-n;i<=n;i+=64){
                    ink.Color=new(31,23,55,135);ink.StrokeWidth=25;
                    c.DrawLine(i,0,i+n,n,ink);c.DrawLine(i,n,i+n,0,ink);
                    ink.Color=gold;ink.StrokeWidth=3;
                    c.DrawLine(i+24,0,i+n+24,n,ink);c.DrawLine(i+24,n,i+n+24,0,ink);
                }
            }else{
                for(int row=0;row<5;row++)for(int col=0;col<5;col++){
                    c.Save();
                    c.Translate(col*64+16+32*(row%2),row*64+24);
                    ink.Color=style==1?new SKColor(255,239,204):gold;
                    ink.StrokeWidth=4;
                    if(style==1){
                        for(int j=0;j<6;j++){
                            c.DrawLine(0,0,0,20,ink);
                            c.DrawLine(-6,15,0,10,ink);c.DrawLine(6,15,0,10,ink);
                            c.RotateDegrees(60);
                        }
                    }else if(style==2){
                        for(int j=0;j<3;j++){
                            float y=10*j-17;
                            c.DrawLine(-7-j*3,y+10,0,y,ink);c.DrawLine(7+j*3,y+10,0,y,ink);
                        }
                        c.DrawLine(0,13,0,19,ink);
                    }else{
                        for(int j=0;j<4;j++){
                            c.DrawLine(-6,0,0,21,ink);c.DrawLine(6,0,0,21,ink);
                            c.RotateDegrees(90);
                        }
                    }
                    c.DrawCircle(31,4,4,ink);
                    c.Restore();
                }
            }
        }
        using var image=SKImage.FromBitmap(bitmap);
        return Texture3D.FromImage(image);
    }
}
