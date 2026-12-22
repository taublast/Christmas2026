using static System.MathF;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;
namespace Christmas;
sealed partial class Card
{
    void Lodge(World3DGl w,V origin,float angle)
    {
        var frame=M.CreateRotationY(angle)*M.CreateTranslation(origin);
        V timber=new(.16f,.063f,.024f),dark=new(.037f,.014f,.011f),window=new(1,.48f,.09f);

        void Box(V p,float x,float y,float z,V col,bool lit=false) =>
            Put(Cube,col,Place(p,x,y,z)*frame,lit);

        void Log(V a,V b,float r)=>Put(Pole,timber,SpanBetween(a,b,r)*frame);

        void Lamp(V p,float size)
        {
            Put(Bulb,window,Place(p,.039f,.051f,.039f)*frame,true);
            w.AddGlow(V.Transform(p,frame),new(Amber,.9f,size));
        }

        Box(new(0,.78f,0),4.8f,3.2f,3.77f,dark);
        for(int j=-4;j<22;j++){
            float y=.203f*j,x=Max(.11f,2.5f-Max(0,y-2.39f)*1.26f);
            foreach(int side in new[]{-1,1}){
                Log(new(-x,y,side*1.88f),new(x,y,side*1.88f),.114f);
                if(j<=12)Log(new(side*2.31f,y,-2.1f),new(side*2.31f,y,2.1f),.113f);
            }
        }
        for(int side=-1;side<=1;side+=2){
            var rot=M.CreateRotationZ(-side*.679f);
            Put(Cube,dark,M.CreateScale(3.68f,.205f,5.04f)*rot*M.CreateTranslation(side*1.38f,3.25f,0)*frame);
            Put(Cube,Powder,M.CreateScale(3.82f,.26f,5.28f)*rot*M.CreateTranslation(side*1.48f,3.45f,0)*frame);
            for(int i=0;i<19;i++){
                float u=i/18f;
                Lamp(new(side*(.08f+2.72f*u),4.19f-2.19f*u-.08f*Sin(3*PI*u),2.56f),.66f);
                Lamp(new(side*2.82f,2.04f-.08f*Sin(3*PI*u),2.47f-u*4.94f),.52f);
            }
            Box(new(side*2.19f,1.02f,2.28f),.155f,2.52f,.155f,dark);
        }

        void Window(float x,float y,float size)
        {
            Box(new(x,y,2),size+.14f,size+.19f,.16f,dark);
            Box(new(x,y,2.09f),size,size,.045f,window,true);
            Box(new(x,y,2.13f),.048f,size,.066f,dark);
            Box(new(x,y,2.13f),size,.044f,.066f,dark);
            Box(new(x,y-size*.56f,2.15f),size+.2f,.078f,.23f,Powder);
            w.AddGlow(V.Transform(new V(x,y,2.21f),frame),new(Amber,.42f,2.9f*size));
        }

        Window(0,3.04f,.79f);Window(-1.4f,1.32f,.92f);Window(1.4f,1.32f,.92f);
        Box(new(0,.85f,2),1,1.94f,.24f,dark);
        Box(new(0,1.34f,2.13f),.62f,.54f,.05f,window,true);
        Box(new(0,1.34f,2.17f),.05f,.56f,.04f,dark);
        Box(new(0,.14f,2.54f),5,.22f,1.3f,timber);
        Box(new(0,.021f,3.28f),2,.17f,.39f,Powder);
        Box(new(1.39f,3.85f,-.64f),.57f,1.93f,.62f,timber);
        Box(new(1.39f,4.82f,-.64f),.74f,.15f,.76f,Powder);
        w.AddParticles(V.Transform(new V(1.39f,4.87f,-.64f),frame),
            new(76,new(.085f),new(.42f,.72f,.05f),new(.16f,.11f,.1f),new(.063f,0,0),4.6f,.32f,1.82f,new(.47f,.5f,.66f,.092f)));
    }
}
