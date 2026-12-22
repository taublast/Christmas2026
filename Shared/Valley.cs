using System.Numerics;
using static System.MathF;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;

namespace Christmas;
sealed partial class Card
{
    static readonly V Powder=new(.117f,.164f,.27f),Bark=new(.072f,.026f,.017f);
    static readonly Mesh3D Pole=Mesh3D.Lathe([(0,-.5f),(1,-.5f),(1,.5f),(0,.5f)],10);

    static M SpanBetween(V a,V b,float radius)
    {
        var d=b-a;
        var x=V.Normalize(V.Cross(d,Abs(d.Y)<d.Length()*.96f?V.UnitY:V.UnitX))*radius;
        var z=V.Normalize(V.Cross(x,d))*radius;
        var c=(a+b)*.5f;
        return new(x.X,x.Y,x.Z,0,d.X,d.Y,d.Z,0,z.X,z.Y,z.Z,0,c.X,c.Y,c.Z,1);
    }

    // Own mesh so level of detail never swaps in the coarse distant ball: the moon is always far and its outline is the whole look.
    static readonly Mesh3D Moon=Mesh3D.LatheSmooth(Enumerable.Range(0,33).Select(i=>(Max(0,Sin(i*PI/32)),-Cos(i*PI/32))).ToArray(),96);

    static Mesh3D Grid(int nx,int nz,Func<float,float,V> sample)
    {
        var v=new V[(nx+1)*(nz+1)];var n=new V[v.Length];var uv=new Vector2[v.Length];
        var indices=new uint[nx*nz*6];int k=0;
        for(int j=0;j<=nz;j++)for(int i=0;i<=nx;i++){
            int a=j*(nx+1)+i;
            uv[a]=new((float)i/nx,(float)j/nz);v[a]=sample(uv[a].X,uv[a].Y);
            if(i*j==0)continue;

            void Tri(int p,int q,int r)
            {
                indices[k++]=(uint)p;indices[k++]=(uint)q;indices[k++]=(uint)r;
                V norm=V.Cross(v[q]-v[p],v[r]-v[p]);
                n[p]+=norm;n[q]+=norm;n[r]+=norm;
            }

            Tri(a,a-1,a-nx-1);Tri(a-1,a-nx-2,a-nx-1);
        }
        for(int i=0;i<n.Length;i++)n[i]=V.Normalize(n[i]);
        return Mesh3D.FromIndexed(v,n,indices,uv);
    }

    static float Snow(float x,float z)
    {
        float d=Sqrt(x*x+z*z);
        float roll=.61f*Sin(.41f*x+.26f*z)+.36f*Cos(.49f*z-.13f*x)+.14f*Sin(x+z*.74f);
        float leveling=Math.Clamp((Sqrt((x+10)*(x+10)+(z+7)*(z+7))-4)*.5f,0,1);
        return -.025f+leveling*Min(1,Max(0,d-3)*.16f)*(.49f+roll)+.014f*Sin(x*5)*Cos(z*4)
            +Max(0,d-15)*(.21f+.12f*Cos(.21f*x)*Sin(.26f*z));
    }

    void Valley(World3DGl w)
    {
        // Celestial sphere, individual luminous stars, moon and layered distant ridges.
        var dome=Grid(48,28,(u,v)=>Rad(u*Tau)*Cos((v-.5f)*3.13f)*100+V.UnitY*Sin((.5f-v)*3.13f)*100);
        var sky=w.Add(dome,new V(.116f));
        using(var b=new SKBitmap(32,1024)){
            using var c=new SKCanvas(b);
            using var shader=SKShader.CreateLinearGradient(new(0,0),new(0,1024),
                [new(1,2,7),new(5,6,28),new(13,21,102),new(123,84,242),new(128,114,244)],
                [0,.37f,.435f,.49f,1],SKShaderTileMode.Clamp);
            using var p=new SKPaint{
                Shader=shader
            };
            c.DrawPaint(p);
            using var image=SKImage.FromBitmap(b);w.SetMap(sky,World3DGl.Map.Base,Texture3D.FromImage(image),false);
        }
        w.SetSurface(sky,unlit:true,doubleSided:true,castsShadow:false,receivesShadow:false);poses.Add(M.Identity);
        var starMesh=Mesh3D.Lathe([(0,-1),(1,0),(0,1)],5);
        for(int i=0;i<2400;i++){
            float r=.024f+.098f*Pow(R(),5);
            Put(starMesh,new(.63f,.74f,1),Place(Rad(R()*Tau)*65+V.UnitY*(5+R()*38),r,r,r),true);
        }
        V moon=new(2,15,-46);
        Put(Moon,new(1.6f,1.72f,2f),Place(moon,1.56f,1.56f,1.56f),true);
        // Soft lunar aureole. Bloom handles bright disk. Lamp glow includes a streak.
        int haze=w.Add(Grid(1,1,(u,v)=>new V((u-.5f)*19,(.5f-v)*19,0)),new V(1));
        using(var b=new SKBitmap(256,256)){
            using var c=new SKCanvas(b);
            using var gradient=SKShader.CreateRadialGradient(new(128,128),128,
                [new(165,201,255,220),new(134,179,255,125),new(86,130,249,49),new(60,97,229,13),new(41,59,150,0)],
                [0,.16f,.31f,.57f,1],SKShaderTileMode.Clamp);
            using var brush=new SKPaint{
                Shader=gradient
            };
            c.DrawPaint(brush);
            using var image=SKImage.FromBitmap(b);
            w.SetMap(haze,World3DGl.Map.Base,Texture3D.FromImage(image),false);
        }
        w.SetSurface(haze,unlit:true,doubleSided:true,castsShadow:false,receivesShadow:false,alphaBlend:true);
        poses.Add(M.CreateWorld(moon,V.Normalize(moon-new V(1,2,9)),V.UnitY));
        Snowfield(w);
        for(int layer=0;layer<2;layer++){
            var peaks=Grid(320,5,(u,v)=>{
                float a=Tau*u;
                float ridge=6+2.3f*Sin(11*a)+1.9f*Cos(17*a)+.72f*Sin(49*a)+.43f*Cos(92*a);
                return Rad(a)*(17+(19+layer*12)*v)+V.UnitY*(-3+(ridge+layer*6)*v+R()*.51f);
            });
            Put(peaks,new(.043f,.058f,.128f),M.Identity);
        }
        Forest();
        Lodge(w,new(-11.1f,.24f,-9.8f),.36f);
        Lodge(w,new(12,.08f,-11),-.57f);
        Lodge(w,new(5,.15f,16),-2.62f);
        Reindeer(w);
    }

    static readonly Mesh3D Ellipsoid=Mesh3D.LatheSmooth(Enumerable.Range(0,13)
        .Select(i=>(Max(0,Sin(i*PI/12)),-Cos(i*PI/12))).ToArray(),18);

    // Tapered leader intersects every whorl, including terminal shoots.
    static readonly Mesh3D Leader=Mesh3D.Lathe([(.017f,-.025f),(.012f,.31f),(.006f,.74f),(.002f,1),(0,1.01f)],8);
    readonly HashSet<Mesh3D> crowns=[];

    void Forest()
    {
        crowns.Clear();
        crowns.Add(Leader);

        Mesh3D Crown(int levels,int branches,bool white)
        {
            var rand=new Random(738);

            float F()=>rand.NextSingle();

            List<V> points=[],normals=[]; List<uint> indices=[];
            for(int i=0;i<levels;i++)for(int j=0;j<branches;j++){
                float t=(i+F()*.57f)/(levels-.36f);
                float a=(j+F()*.7f)*Tau/branches+i*2.4f;
                float radius=(.025f+.228f*Pow(1-t,.76f))*(.66f+.45f*F());
                V dir=Rad(a),across=Rad(a+PI/2);
                V root=V.UnitY*(.18f+.82f*t);
                // Caps follow branch curvature, leaving fringes and tips exposed.
                float load=.73f+.23f*F(),sag=.27f+.24f*F()-.18f*t*t;
                int steps=levels>10?3:2;
                for(int l=0;l<=steps;l++){
                    float u=l/(float)steps;
                    float reach=u*(white?load:1);
                    V center=root+radius*(dir*reach-V.UnitY*(reach*(sag+.33f)-reach*reach*.33f));
                    float width=radius*(.38f-.37f*u)*(white?.72f:1);
                    for(int q=-1;q<=1;q++){
                        float fringe=F(),drop=F();
                        float spread=width*(.67f+fringe*.57f);
                        float forward=Abs(q)*radius*(.06f+.20f*fringe)*(1-u);
                        float down=Abs(q)*width*(.45f+.48f*drop);
                        V tip=center+across*(q*spread)+dir*forward-V.UnitY*down;
                        if(white)tip+=V.UnitY*(width*(q==0?.21f:.04f)+radius*.007f);
                        uint b=(uint)points.Count;
                        points.Add(tip);
                        normals.Add(V.Normalize(V.UnitY*(white?1:.58f)+dir*(.65f-.59f*u)+across*q*.82f));
                        if(l>0&&q>-1)indices.AddRange([b-4,b-1,b,b-4,b,b-3]);
                    }
                }
            }
            // Overlapping, fluted skirts form shaded foliage beneath the branch tips.
            // Append directly to the green mesh so they share the same draw call.
            if(!white){
                int sides=levels>10?13:9;
                for(int i=0;i<levels;i++){
                    float t=i/(float)levels;
                    float y=.18f+.82f*t;
                    float radius=.004f+.127f*Pow(1-t,.96f);
                    uint top=(uint)points.Count;
                    points.Add(new V(0,Min(1,y+(.92f-.23f*t)/levels),0));
                    normals.Add(V.UnitY);
                    for(int j=0;j<sides;j++){
                        V outwards=Rad(j*Tau/sides+i*2.4f);
                        float length=radius*(.61f+.64f*F());
                        V rim=outwards*length+V.UnitY*(y-length*(.26f+.55f*F()));
                        points.Add(rim);
                        normals.Add(V.Normalize(outwards+V.UnitY*(.15f+.48f*F())));
                        uint here=top+1+(uint)j,next=top+1+(uint)((j+1)%sides);
                        indices.AddRange([top,here,next]);
                    }
                }
            }
            return Mesh3D.FromIndexed(points.ToArray(),normals.ToArray(),indices.ToArray());
        }

        for(int layer=0;layer<2;layer++){
            var need=Crown(layer==0?11:7,layer==0?9:5,false);
            var frost=Crown(layer==0?11:7,layer==0?9:5,true);
            crowns.Add(need);crowns.Add(frost);
            distantTrees[need]=Crown(6,3,false);
            distantTrees[frost]=Crown(6,3,true);
            for(int i=0;i<(layer==0?47:165);i++){
                float angle=i*2.399963f;
                V p=Rad(angle)*(layer==0?14+R()*4:19+R()*12);
                if(i==0&&layer==0)p=new(-13,0,-1.2f);
                if(i==1&&layer==0)p=new(12.7f,0,-10.5f);
                float h=3+R()*6;
                p.Y=Snow(p.X,p.Z)-.15f;
                float breadth=h*(.73f+.31f*(.5f+.5f*Sin(i*31.7f)));
                var mat=M.CreateScale(breadth,h,breadth)*M.CreateRotationY(Tau*R())*M.CreateTranslation(p);
                Put(need,new(.011f,.034f,.057f),mat);
                Put(frost,new(.108f,.146f,.245f),mat);
                Put(Leader,Bark,mat);
            }
        }
    }
}
