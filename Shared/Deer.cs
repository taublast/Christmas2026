using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;
namespace Christmas;
sealed partial class Card
{
    // Mint CC0 reindeer. This asset has one primitive, packed float streams
    // and uint indices. Read its views directly into World3D instance data.
    int deerId,eyes,headId,bodyFur;
    float nextShake=6,shakeStart=-10,side=1;

    M NeckMotion()
    {
        if(!profile&&clock>=nextShake){
            shakeStart=clock;
            nextShake=clock+8+Random.Shared.NextSingle()*10;
            side=Random.Shared.Next(2)==0?-1:1;
        }
        return ShakePose(clock-shakeStart,side);
    }

    static M ShakePose(float t,float side)
    {
        if(t<0||t>=1.46f)return M.Identity;

        static float Ease(float x)
        {
            x=Math.Clamp(x,0,1);
            return x*x*(3-2*x);
        }

        float dip=Ease(t/.35f)*(1-Ease((t-.87f)/.59f));
        float u=Math.Clamp((t-.26f)/.79f,0,1);
        float wave=side*Ease(u*6)*(1-Ease((u-.5f)*2));
        float phase=MathF.Tau*(3.65f*u-.54f*u*u);
        float roll=.29f*wave*MathF.Sin(phase);
        float yaw=.145f*wave*MathF.Sin(phase+.72f);
        float pitch=.36f*dip+.024f*wave*MathF.Sin(phase*2);
        var joint=new V(0,.165f,.385f);
        return M.CreateTranslation(-joint)*M.CreateFromYawPitchRoll(yaw,pitch,roll)*M.CreateTranslation(joint);
    }

    void Reindeer(World3DGl w)
    {
        using var stream=typeof(Card).Assembly.GetManifestResourceStream("Christmas.Reindeer.glb");
        using var reader=new BinaryReader(stream);
        if(reader.ReadUInt32()!=0x46546c67||reader.ReadUInt32()!=2)throw new InvalidDataException();
        reader.ReadUInt32();
        int size=reader.ReadInt32(); reader.ReadUInt32();
        using var json=JsonDocument.Parse(reader.ReadBytes(size));
        var views=json.RootElement.GetProperty("bufferViews");
        reader.ReadUInt64();
        var origin=stream.Position;

        byte[] Read(int i)
        {
            var view=views[i];
            stream.Position=origin+view.GetProperty("byteOffset").GetInt32();
            return reader.ReadBytes(view.GetProperty("byteLength").GetInt32());
        }

        var v=MemoryMarshal.Cast<byte,V>(Read(0));
        var n=MemoryMarshal.Cast<byte,V>(Read(1));
        var uv=MemoryMarshal.Cast<byte,Vector2>(Read(2));
        var idx=MemoryMarshal.Cast<byte,uint>(Read(3));
        List<uint> coat=[],nose=[],skull=[],rack=[];
        var powder=new List<(M pose,bool moves)>();
        var frost=new Random(1729);
        // Trace antler beams down to their roots, including rear forks behind neck.
        var bone=new bool[v.Length];
        for(int i=0;i<v.Length;i++)bone[i]=v[i].Y>.368f;
        bool changed=true;
        while(changed){
            changed=false;
            for(int q=0;q<idx.Length;q+=3){
                if(!(bone[idx[q]]||bone[idx[q+1]]||bone[idx[q+2]]))continue;
                for(int u=q;u<q+3;u++){
                    int b=(int)idx[u];
                    if(!bone[b]&&v[b].Y>.288f){bone[b]=true;changed=true;}
                }
            }
        }

        // Overlap tapered neck ends so rotation never opens a slit in the coat.
        static float Neck(V p)=>p.Y+.36f*p.Z-.285f;

        List<V> hair=[],normals=[];
        List<Vector2> colors=[];
        List<uint> triangles=[],tufts=[];
        Random random=new(37);

        float Rand()=>random.NextSingle();

        for(int q=0;q<idx.Length;q+=3){
            int i=(int)idx[q],j=(int)idx[q+1],k=(int)idx[q+2];
            var mid=(v[i]+v[j]+v[k])/3;
            bool wet=mid.Z>.665f&&mid.Y>.156f&&mid.Y<.22f;
            bool tine=bone[i]||bone[j]||bone[k];
            if(!wet&&mid.Y>-.095f&&mid.Z<.64f)
                Dust(powder,frost,v[i],v[j],v[k],n[i],n[j],n[k],tine,tine||Neck(mid)>0);
            if(tine){rack.AddRange([idx[q],idx[q+1],idx[q+2]]);continue;}
            if(wet)nose.AddRange([idx[q],idx[q+1],idx[q+2]]);
            else {
                if(Neck(mid)<.052f)coat.AddRange([idx[q],idx[q+1],idx[q+2]]);
                if(Neck(mid)>-.052f)skull.AddRange([idx[q],idx[q+1],idx[q+2]]);
            }
            if(wet||mid.Y>.32f||mid.Z<.035f||mid.Y<-.24f||mid.Z>.63f)continue;
            // Distribute guard hairs by surface area. Grow along local tangent
            // toward shoulder, with root UV shared by all vertices of each hair.
            float area=V.Cross(v[j]-v[i],v[k]-v[i]).Length()*.5f;
            int count=(int)(area*94000+Rand());
            for(int t=0;t<count;t++){
                float x=Rand(),y=Rand();
                if(x+y>1){x=1-x;y=1-y;}
                float z=1-x-y;
                V root=v[i]*x+v[j]*y+v[k]*z;
                if(MathF.Abs(root.Y-.247f)<.027f&&MathF.Abs(root.Z-.508f)<.035f)continue;
                V normal=V.Normalize(n[i]*x+n[j]*y+n[k]*z);
                V comb=new((Rand()-.5f)*.37f,root.Y>.16f?-.22f:-.95f,-.76f);
                comb-=normal*V.Dot(comb,normal);
                V across=V.Normalize(V.Cross(normal,comb))*(.00042f+Rand()*.00042f);
                float len=(.44f+Rand()*.79f)*(root.Y<.12f?.018f:.0078f);
                V end=root+len*(normal*(.25f+.42f*Rand())+comb);
                Vector2 color=uv[i]*x+uv[j]*y+uv[k]*z;
                uint start=(uint)hair.Count;
                hair.Add(root-across);hair.Add(root+across);hair.Add(end);
                normals.Add(normal);normals.Add(normal);normals.Add(V.Normalize(normal+comb*.24f));
                colors.Add(color);colors.Add(color);colors.Add(color);
                var strand=Neck(root)>0?tufts:triangles;
                strand.Add(start);strand.Add(start+1);strand.Add(start+2);
            }
        }

        var body=v.ToArray();var head=v.ToArray();
        for(int i=0;i<v.Length;i++){
            float offset=Neck(v[i]);
            body[i]-=n[i]*Math.Clamp(offset*.54f,0,.047f);
            head[i]+=n[i]*Math.Clamp(offset*.54f,-.047f,0);
        }
        var mesh=Mesh3D.FromIndexed(body,n,coat.ToArray(),uv);
        deerId=w.Add(mesh,new(.75f,.64f,.59f),roughness:1);
        using var image=SKImage.FromEncodedData(Read(4));
        using var linear=new SKBitmap(image.Width,image.Height);
        using var canvas=new SKCanvas(linear);
        using var filter=SKColorFilter.CreateSrgbToLinearGamma();
        using var ink=new SKPaint{
            ColorFilter=filter
        };
        canvas.DrawImage(image,0,0,new SKSamplingOptions(SKFilterMode.Nearest),ink);
        using var tex=SKImage.FromBitmap(linear);
        var pigment=Texture3D.FromImage(tex);
        var rough=Texture3D.Decode(Read(5));
        var detail=Texture3D.Decode(Read(6));

        void Maps(int id)
        {
            w.SetMap(id,World3DGl.Map.Base,pigment,false);
            w.SetMap(id,World3DGl.Map.MetalRoughness,rough,false);
            w.SetMap(id,World3DGl.Map.Normal,detail,false);
        }

        Maps(deerId);
        V pos=new(3.04f,0,1.08f);
        var model=M.CreateTranslation(0,.945f,0)*M.CreateScale(1.61f)*M.CreateRotationY(-.88f)
            *M.CreateTranslation(pos.X,Snow(pos.X,pos.Z),pos.Z);
        poses.Add(model);
        headId=w.Add(Mesh3D.FromIndexed(head,n,skull.ToArray(),uv),new(.75f,.64f,.59f),roughness:1);
        Maps(headId);
        poses.Add(model);
        int muzzle=w.Add(Mesh3D.FromIndexed(v,n,nose.ToArray(),uv),new(.042f,.021f,.019f),roughness:.26f,coat:.78f,coatRoughness:.18f);
        w.SetSurface(muzzle,reflection:.32f);
        w.SetReceiver(muzzle,false,.63f);
        poses.Add(model);
        bodyFur=w.Add(Mesh3D.FromIndexed(hair.ToArray(),normals.ToArray(),triangles.ToArray(),colors.ToArray()),
            new(.83f,.7f,.64f),roughness:.94f);
        w.SetMap(bodyFur,World3DGl.Map.Base,pigment,false);
        w.SetSurface(bodyFur,doubleSided:true,castsShadow:false);
        poses.Add(model);
        int face=w.Add(Mesh3D.FromIndexed(CollectionsMarshal.AsSpan(hair),CollectionsMarshal.AsSpan(normals),tufts.ToArray(),CollectionsMarshal.AsSpan(colors)),
            new(.83f,.7f,.64f),roughness:.94f);
        w.SetMap(face,World3DGl.Map.Base,pigment,false);
        w.SetSurface(face,doubleSided:true,castsShadow:false);
        poses.Add(model);
        Antlers(w,model,v,n,rack);
        Settle(w,model,powder);
        eyes=w.Count;

        // Layered cornea, pupil and tiny warm reflections in model space.
        void Pair(V color,V center,V radii,bool shine=false)
        {
            int id=w.Add(Ellipsoid,color,2,roughness:.15f,coat:1,coatRoughness:.08f);
            w.SetSurface(id,unlit:shine,castsShadow:false);
            if(!shine){w.SetSurface(id,reflection:.85f,castsShadow:false);w.SetReceiver(id,false,.93f);}
            foreach(int side in new[]{-1,1}){
                var socket=M.CreateRotationY(side*1.05f)*M.CreateTranslation(side*.096f,.247f,.508f);
                poses.Add(M.CreateScale(radii)*M.CreateTranslation(center)*socket*model);
            }
        }

        Pair(new(.04f,.013f,.006f),new(0,0,-.003f),new(.016f,.0105f,.010f));
        Pair(new(.001f,.001f,.003f),new(0,0,.005f),new(.011f,.0065f,.003f));
        Pair(new(1,.78f,.45f),new(-.004f,.003f,.008f),new(.00165f),true);
        Pair(new(.53f,.64f,.96f),new(.004f,.001f,.008f),new(.00092f),true);
        Pair(new(.088f,.035f,.018f),new(0,.012f,.006f),new(.018f,.003f,.004f));
    }
}
