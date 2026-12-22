using System.Numerics;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;
using static System.MathF;
namespace Christmas;
sealed partial class Card
{
    int antlers,snowBase;
    bool[] onHead=[];
    readonly record struct Flight(M Anchor,V Velocity);
    Flight[] leftFlight=[],rightFlight=[];

    void Antlers(World3DGl w,M model,ReadOnlySpan<V> v,ReadOnlySpan<V> n,List<uint> indices)
    {
        // Grain follows height, with darker channels in the beam and bleached tips.
        var uv=new Vector2[v.Length];
        var ridges=n.ToArray();
        for(int i=0;i<v.Length;i++){
            var p=v[i];
            float u=p.X*.91f+p.Z*.59f+.019f*Sin(p.Y*13+p.Z*9);
            uv[i]=new(u,p.Y);
            var tangent=new V(.91f,0,.59f);
            tangent-=n[i]*V.Dot(tangent,n[i]);
            ridges[i]=V.Normalize(n[i]+tangent*(.054f*Sin(387*u)+.035f*Sin(731*u)));
        }
        using var bark=new SKBitmap(512,512);
        var pixels=new SKColor[512*512];
        var rand=new Random(423);
        for(int y=0;y<512;y++)for(int x=0;x<512;x++){
            float h=y/512f;
            float t=x+.83f*Sin(y*.065f+x*.03f)+.48f*Sin(y*.17f);
            float vein=.5f+.5f*Sin(.81f*t+Sin(.33f*t));
            float grain=.78f+.065f*Sin(.29f*t)+.072f*Sin(t*2.17f)-.17f*Pow(vein,6)+rand.NextSingle()*.40f;
            float worn=Pow(Math.Clamp((h-.49f)*2.1f,0,1),2);
            var rgb=V.Lerp(new V(39,25,15),new V(174,142,98),worn)*grain;
            pixels[y*512+x]=new((byte)Min(255,rgb.X),(byte)Min(255,rgb.Y),(byte)Min(255,rgb.Z));
        }
        bark.Pixels=pixels;
        using var image=SKImage.FromBitmap(bark);
        antlers=w.Add(Mesh3D.FromIndexed(v,ridges,indices.ToArray(),uv),V.One,roughness:.96f);
        w.SetMap(antlers,World3DGl.Map.Base,Texture3D.FromImage(image),true);
        poses.Add(model);
    }

    // Sample exposed triangles once. Keep local anchors so powder follows head rotation.
    static void Dust(List<(M,bool)> flakes,Random r,V a,V b,V c,V na,V nb,V nc,bool tine,bool moves)
    {
        if(na.Y+nb.Y+nc.Y<.6f)return;
        int samples=(int)(V.Cross(b-a,c-a).Length()*(tine?3150:1200)+r.NextSingle());
        for(int i=0;i<samples;i++){
            float u=r.NextSingle(),v=r.NextSingle();
            if(u+v>1){u=1-u;v=1-v;}
            V p=a*u+b*v+c*(1-u-v);
            V n=V.Normalize(na*u+nb*v+nc*(1-u-v));
            float patch=Sin(p.X*47+p.Z*28)+Sin(p.Z*61-p.Y*24)+Cos(p.X*117+p.Z*74);
            if(n.Y<.46f||r.NextSingle()>n.Y*.65f+patch*.23f)continue;
            if(Abs(p.Y-.247f)<.028f&&Abs(p.Z-.508f)<.038f)continue;
            float radius=(tine?.0088f:.013f)*(.28f+r.NextSingle()*.92f);
            var basis=M.CreateWorld(p+n*(tine?.0004f:p.Z>.035f?.003f:.0008f),V.Normalize(V.Cross(n,V.UnitX)),n);
            flakes.Add((M.CreateScale(radius,radius*.35f,radius*.84f)*M.CreateRotationY(r.NextSingle()*Tau)*basis,moves));
        }
    }

    void Settle(World3DGl w,M model,List<(M pose,bool moves)> flakes)
    {
        var grain=Mesh3D.LatheSmooth([(0,-.65f),(.96f,-.1f),(.74f,.58f),(0,1)],4);
        snowBase=w.Add(grain,new(.24f,.32f,.46f),flakes.Count,roughness:1);
        w.SetSurface(snowBase,castsShadow:false);
        onHead=new bool[flakes.Count];
        for(int i=0;i<flakes.Count;i++){
            onHead[i]=flakes[i].moves;
            poses.Add(flakes[i].pose*model);
        }
        // Both shake directions have fixed release poses. Bake once before playback.
        leftFlight=BakeFlight(model,-1);
        rightFlight=BakeFlight(model,1);
    }

    Flight[] BakeFlight(M model,float direction)
    {
        M.Invert(model,out var inv);
        var flight=new Flight[onHead.Length];
        for(int group=0;group<12;group++){
            float at=.32f+group*.046f;
            var release=inv*ShakePose(at,direction)*model;
            var prior=inv*ShakePose(at-.024f,direction)*model;
            for(int i=group;i<onHead.Length;i+=12){
                if(!onHead[i])continue;
                var rest=poses[snowBase+i];
                var anchor=rest*release;
                var velocity=(anchor.Translation-(rest*prior).Translation)*19f;
                velocity+=new V(.43f*Sin(i*37f),.56f,.38f*Cos(i*21f));
                flight[i]=new(anchor,velocity);
            }
        }
        return flight;
    }

    void AnimatePowder(M[] a,M swing,float age)
    {
        var hidden=M.CreateTranslation(0,0,1000);

        var flight=side<0?leftFlight:rightFlight;
        for(int i=0;i<onHead.Length;i++){
            int j=snowBase+i;
            if((mask&256)!=0){a[j]=hidden;continue;}
            float seed=(i*137%997)/997f;
            if(!onHead[i]){
                if(clock<seed*4-2)a[j]=hidden;
                continue;
            }
            int group=i%12;
            float t=age-(.32f+group*.046f);
            if(seed>.16f&&t>=0&&t<.7f+seed*7){
                if(t>.55f){a[j]=hidden;continue;}
                var (anchor,velocity)=flight[i];
                a[j]=M.CreateScale(1-t/.55f)*anchor*M.CreateTranslation(velocity*t-V.UnitY*(4.9f*t*t));
            }else a[j]*=swing;
        }
    }
}

