using static System.MathF;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;

namespace Christmas;
sealed partial class Card
{
    static Mesh3D Needles(bool detail=false,bool distant=false)
    {
        List<V> v=[],n=[];List<uint> idx=[];
        var r=new Random(24);

        // Connect sprays to curved leader. Each pair of needles fans out
        // from its own twig, with younger growth pointing toward the tip.
        V Spine(float z)=>new(.013f*Sin(6*z),.18f*z*z-.17f*z,z);

        void Blade(V p,V tip,V edge,V normal)
        {
            uint b=(uint)v.Count;
            v.AddRange([p-edge,p+edge,tip]);
            n.AddRange([normal,normal,V.Normalize(normal+V.UnitY*.35f)]);
            idx.AddRange([b,b+1,b+2]);
        }

        // Preserve fine sprays beside ornaments. Inner growth is hidden by trunk and lower branches.
        int sprays=distant?6:detail?14:8, blades=distant?2:detail?14:7;
        float start=detail?0:.34f, stride=(1-start)/sprays;
        for(int j=0;j<sprays;j++){
            float f=start+j*stride,side=j%2==0?-1:1;
            V basePos=Spine(f);
            Blade(basePos,Spine(f+stride),V.UnitX*(.013f-.007f*f),V.UnitY);
            V stem=new(side*(.175f-.145f*f),r.NextSingle()*.09f-.045f,.17f-.095f*f);
            V axis=V.Normalize(stem),lateral=V.Normalize(V.Cross(V.UnitY,axis));
            Blade(basePos,basePos+stem,lateral*.009f,V.UnitY);
            for(int k=0;k<blades;k++){
                float t=k/(float)blades;
                var p=basePos+stem*t;
                float sign=k%2==0?1:-1;
                var dir=axis*(.54f+.46f*t)+lateral*(sign*(.97f-.54f*t))+V.UnitY*(r.NextSingle()*.98f-.33f);
                var tip=p+dir*((.067f+.034f*r.NextSingle())*(1-.32f*f));
                var across=V.Normalize(V.Cross(V.UnitY,dir)+V.UnitY*(sign*.63f));
                var norm=V.Normalize(V.Cross(dir,across));
                Blade(p,tip,across*(.008f-.003f*t)*(distant?5:detail?1:1.65f),norm);
            }
        }
        return Mesh3D.FromIndexed(v.ToArray(),n.ToArray(),idx.ToArray());
    }

    static Mesh3D Star()
    {
        List<V> v=[],n=[];List<uint> idx=[];

        V Ray(int i)=>new V(Sin(i*PI/5),Cos(i*PI/5),0)*(i%2==0?.47f:.204f);

        for(int i=0;i<10;i++)for(int k=-1;k<=1;k+=2){
            V p=new(0,0,.145f*k),b=Ray(i),c=Ray(i+1);
            if(k==1)(b,c)=(c,b);
            var norm=V.Normalize(V.Cross(b-p,c-p));
            uint j=(uint)v.Count;
            v.AddRange([p,b,c]);n.AddRange([norm,norm,norm]);idx.AddRange([j,j+1,j+2]);
        }
        return Mesh3D.FromIndexed(v.ToArray(),n.ToArray(),idx.ToArray());
    }

    static readonly Mesh3D Sprig=Needles(true);
    static readonly Mesh3D Bulb=Mesh3D.LatheSmooth([(0,-1),(.71f,-.71f),(1,0),(.71f,.71f),(0,1)],9);
    static readonly Mesh3D Collar=Mesh3D.Lathe([(0,-.13f),(.31f,-.13f),(.31f,-.085f),(.265f,-.075f),(.26f,.067f),(.295f,.076f),(.29f,.109f),(.22f,.147f),(0,.147f)],12);

    static Mesh3D Ring(float radius)=>Mesh3D.LatheSmooth(Enumerable.Range(0,6)
        .Select(i=>(1+radius*Cos(i*Tau/5),radius*Sin(i*Tau/5))).ToArray(),14);

    static readonly Mesh3D Hook=Ring(.102f);

    static V Rad(float a)=>new(Sin(a),0,Cos(a));

    void Tree(World3DGl w)
    {
        Put(Cube,new(.16f,.043f,.014f),Place(new(0,.49f,0),.38f,1,.38f));
        for(int i=0;i<28;i++){
            float y=.64f+i*.182f, radius=1.95f-i*.066f;
            Put(Fir,Pine*.045f,Place(new(0,y,0),radius*.59f,Min(1.6f,radius*1.6f),radius*.73f));
            for(int j=0;j<25;j++){
                float a=j*Tau/25+i*1.79f;
                float len=radius*(.68f+.31f*R());
                var m=M.CreateScale(len*.81f,1.3f,len)*M.CreateRotationZ(R()-.5f)*M.CreateRotationX(.35f*R()-.125f-i*.005f)
                    *M.CreateRotationY(a)*M.CreateTranslation(0,y+R()*.135f,0);
                Put(Branch,j%3==0?Pine*.54f:Pine*.23f,m);
                Put(Branch,j%2==0?Pine*.13f:Pine*.38f,M.CreateRotationZ(-.65f)*M.CreateRotationY(.115f)*M.CreateTranslation(0,.066f,0)*m);
                if(R()<.47f)Put(Branch,new(.27f,.33f,.5f),M.CreateScale(.56f,.46f,.48f)*M.CreateTranslation(0,.078f,.47f)*m);
            }
        }
        int count=0;
        for(int i=0;i<280;i++){
            float u=i/280f,a=u*Tau*8;
            V p=Rad(a)*(1.91f-1.75f*u)+V.UnitY*(.68f+4.94f*u+.078f*Cos(3*a));
            Put(Bulb,new(1,.73f,.27f),Place(p,.026f,.032f,.026f),true);
            int id=w.AddGlow(p,new(V.One,1,.415f,6));
            if(count++==0)first=id;
        }
        twinkle=new System.Numerics.Vector4[count];
        for(int i=0;i<110;i++){
            float u=1-Sqrt(1-i/112f),a=i*2.39996f;
            V p=Rad(a)*(1.85f-1.67f*u)+V.UnitY*(.78f+4.86f*u);
            float r=(.072f+.073f*R())*(1-.36f*u);
            Put(Ball,(i%5) switch{0 or 3=>Ruby,1=>Violet,_=>Gold},Place(p,r,r,r));
            Put(Collar,Gold,Place(p+V.UnitY*r,r,r,r,a));
            Put(Hook,Gold,M.CreateScale(r*.17f,r*.18f,r*.218f)*M.CreateRotationX(PI*.5f)*M.CreateRotationY(a)*M.CreateTranslation(p+V.UnitY*r*1.32f));
            V top=p+V.UnitY*r*1.52f, hook=top+V.UnitY*(.035f+.23f*r)-Rad(a)*.018f;
            V anchor=hook-Rad(a)*(.30f+.23f*u)+V.UnitY*.06f;
            Put(Pole,Gold,SpanBetween(top,hook,.0037f));
            Put(Pole,Bark,SpanBetween(anchor,hook,.009f));
            Put(Sprig,Pine*.4f,M.CreateScale(.39f,.65f,.36f+.23f*u)*M.CreateRotationX(.135f)*M.CreateRotationY(a)*M.CreateTranslation(anchor));

        }
        Put(Collar,Gold,Place(NetBall+V.UnitY*NetSize,NetSize,NetSize,NetSize));
        Put(Hook,Gold,M.CreateScale(NetSize*.17f,NetSize*.18f,NetSize*.218f)*M.CreateRotationX(PI*.5f)*M.CreateTranslation(NetBall+V.UnitY*NetSize*1.32f));
        for(int i=0;i<19;i++){
            float angle=(i-5)*Tau/19;
            float h=.32f+.36f*R(),size=.405f+R()*.22f;
            M mat=M.CreateRotationY(angle+.55f)*M.CreateTranslation(Rad(angle)*(1.65f+.44f*R()));
            var wrap=Wrapping[i%Wrapping.Length];
            Put(wrap,V.One,Place(new(0,h/2,0),size-.023f,h,size-.023f)*mat);
            Put(wrap,V.One,Place(new(0,h-.045f,0),size,.09f,size)*mat);
            Put(Ribbon,V.One,Place(new(0,h/2,0),.092f,h+.006f,size+.01f,PI/2)*mat);
            Put(Ribbon,V.One,Place(new(0,h/2,0),.099f,h+.012f,size+.01f)*mat);
            Put(Ball,Gold,Place(new(0,h+.048f,0),.061f,.049f,.052f)*mat);
            // Front gift carries .NET tag on its camera side.
            if(i==5)netTag=Place(new(0,h*.5f,size/2+.012f),size*.8f,size*.4f,.012f)*mat;
            foreach(int side in new[]{-1,1})Put(Bow,Gold,M.CreateScale(.115f,.055f,.114f)*M.CreateRotationZ(side*.43f)*M.CreateTranslation(side*.1f,h+.068f,0)*mat);
        }
    }

    static readonly Mesh3D Bow=Ring(.185f);
}
