using System.Numerics;
using static System.MathF;
using V=System.Numerics.Vector3;

namespace Christmas;
sealed partial class Card
{
    // World XZ. Trail runs backward from current stance. All 4 hoof
    // contacts were measured on transformed vertices of Reindeer.glb.
    static readonly Vector2[] Hooves=[new(2.73f,1.09f),new(2.97f,1.38f),
        new(3.60f,.34f),new(3.86f,.68f)];
    static readonly Vector2[] Approach=[
        new(3.73f,.51f),new(4.20f,.19f),new(4.69f,.18f),new(5.10f,.47f),
        new(5.31f,.94f),new(5.29f,1.48f),new(5.01f,2.01f),new(4.60f,2.51f),
        new(4.11f,2.95f),new(3.65f,3.43f),new(3.30f,3.96f),new(3.12f,4.54f),
        new(3.18f,5.14f),new(3.43f,5.73f),new(3.82f,6.25f)];

    // Allocate close spacing to hoof prints. All bands share vertices and
    // normals so low winter light can rake across them without seams.
    const int SnowSide=180;

    static float SnowAxis(int i,float start,float step,int near,int far)
    {
        float end=start+(far-near)*step;
        if(i<near){
            float t=(near-i)/(float)near;
            return start-(near-i)*step-(start+32.5f-near*step)*t*t*t;
        }
        if(i>far){
            float t=(i-far)/(float)(SnowSide-1-far);
            return end+(i-far)*step+(32.5f-end-(SnowSide-1-far)*step)*t*t*t;
        }
        return start+(i-near)*step;
    }

    static float Bank(float d)
    {
        float a=Max(0,1-d*d);
        return a*a;
    }

    void Snowfield(World3DGl w)
    {
        const int side=SnowSide;
        var tint=new SKColor[side*side];
        var random=new Random(298);
        var steps=new (Vector2 center,Vector2 direction)[Approach.Length-2];
        for(int i=1;i<Approach.Length-1;i++){
            Vector2 dir=Vector2.Normalize(Approach[i-1]-Approach[i+1]);
            var across=new Vector2(-dir.Y,dir.X);
            float lane=(i%2==0?1:-1)*(.128f+random.NextSingle()*.052f);
            steps[i-1]=(Approach[i]+lane*across,dir);
        }
        int pixel=0;
        var field=Grid(side-1,side-1,(u,v)=>{
            float x=SnowAxis(pixel%side,2.34f,.036f,49,141);
            float z=SnowAxis(side-1-pixel/side,-.25f,.052f,35,151);
            float d=Sqrt(x*x+z*z);
            float shelter=Bank((x-3.27f)*.79f)*Bank((z-.88f)*.85f);
            float drift=.62f*Sin(3.1f*z+1.68f*x+.76f*Sin(2.2f*x-z))+.38f*Cos(4.3f*z-.63f*x);
            float ripple=Sin(9.7f*z+4.9f*x+1.7f*Sin(2.3f*x+z)+drift);
            float grain=random.NextSingle()-.5f;
            float amount=Math.Clamp((d-1.8f)*.83f,0,1)*(1-shelter);
            float h=Snow(x,z)+amount*(.039f*drift+.008f*ripple+.006f*grain);
            // Raised windward lips around parcels and shallow powder under deer.
            h+=.068f*Bank((d-2.22f-.083f*drift)/.42f);
            h+=shelter*(.026f-h);
            float shade=1+.065f*drift+.023f*ripple+.034f*grain
                -.34f*Bank(d/2.75f)-.31f*shelter;
            if(x>2.25f && x<7 && z>-.55f && z<6.05f){
                var p=new Vector2(x,z);
                foreach(var foot in Hooves){
                    float r=Vector2.Distance(foot,p);
                    h+=.025f*Bank((r-.158f)/.084f)-.029f*Bank(r/.15f);
                    shade-=.53f*Bank(r/.32f);
                }
                foreach(var (center,dir) in steps){
                    var delta=p-center;
                    if(delta.LengthSquared()>.071f)continue;
                    float along=Vector2.Dot(delta,dir);
                    float lateral=Abs(delta.X*dir.Y-delta.Y*dir.X);
                    // Hoof halves narrow and splay slightly toward toes.
                    float a=along/.155f,b=(lateral-.064f-.095f*along)/(.055f-.06f*along);
                    float r=Sqrt(a*a+b*b)+grain*.15f;
                    float packed=Math.Clamp((1.24f-r)*2.2f,0,1);
                    float lip=Bank((r-1.37f)/.56f);
                    h+=.021f*lip-.048f*packed;
                    shade+=.13f*lip-.65f*packed-.18f*Bank(delta.Length()/.26f);
                }
            }
            shade=Math.Clamp(shade,.30f,1.2f);
            tint[pixel++]=new((byte)(201*shade),(byte)(207*shade),(byte)(172*shade+47));
            return new(x,h,z);
        });
        int id=w.Add(field,new(.245f,.325f,.47f),roughness:.98f);
        w.SetSurface(id,castsShadow:false);
        poses.Add(Matrix4x4.Identity);
        using var map=new SKBitmap(side,side);
        map.Pixels=tint;
        // Interpolate low-frequency tint, then add fine crystal grain. Shared
        // UVs keep grain anchored to slopes as camera moves past prints.
        using var detail=new SKBitmap(side*4,side*4);
        using(var canvas=new SKCanvas(detail)){
            using var source=SKImage.FromBitmap(map);
            canvas.DrawImage(source,SKRect.Create(detail.Width,detail.Height),
                new SKSamplingOptions(SKFilterMode.Linear,SKMipmapMode.None));
            using var noise=new SKBitmap(128,128);
            var pixels=new SKColor[128*128];
            for(int i=0;i<pixels.Length;i++){
                byte v=(byte)random.Next(48,208);
                pixels[i]=new(v,v,v);
            }
            noise.Pixels=pixels;
            using var shader=SKShader.CreateBitmap(noise,SKShaderTileMode.Repeat,SKShaderTileMode.Repeat);
            using var paint=new SKPaint{
                Shader=shader,
                BlendMode=SKBlendMode.Overlay,
                Color=SKColors.White.WithAlpha(75)
            };
            canvas.DrawPaint(paint);
        }
        using var image=SKImage.FromBitmap(detail);
        w.SetMap(id,World3DGl.Map.Base,Texture3D.FromImage(image),false);
    }
}
