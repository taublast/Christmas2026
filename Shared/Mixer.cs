using static System.MathF;
using M=System.Numerics.Matrix4x4;
using V=System.Numerics.Vector3;
namespace Christmas;
sealed partial class Card
{
    readonly float[] levels=new float[6];
    readonly bool[] muted=new bool[6];
    int strip,flameGlow;
    const int Puffs=4;
    const float PuffDelay=.105f, PuffLife=1.15f;
    readonly int[] smoke=new int[6*Puffs];
    readonly float[] extinguishedAt=new float[6];
    readonly bool[] smoking=new bool[6];
    readonly System.Numerics.Vector4[] fire=new System.Numerics.Vector4[6];
    // One layout anchors 3D transforms, DrawnUI labels and gesture bounds.
    const float FlameRoom=48;
    float PanelWidth,PanelLeft,PanelTop,TapTop,TapBottom;

    internal (double left,double width,double labelY) SetChannels(double w,double h)
    {
        bool bottom=CardQuality.IsMobile;
        double width=bottom?Math.Min(w*.88,Math.Max(252,h*.53)):Math.Min(w*.94,Math.Min(w-66,h*.53));
        double left=bottom?(w-width)/2:w-width-56;
        double unit=width/384;
        double top=bottom?banner.TranslationY-Math.Max(13,15*unit)-(92+FlameRoom)*unit:.09*h;
        PanelWidth=(float)(width/w);
        PanelLeft=(float)(left/w);
        PanelTop=(float)(top/h);
        TapTop=PanelTop;
        TapBottom=(float)((top+(104+FlameRoom)*unit)/h);
        return (left,width,top+(92+FlameRoom)*unit);
    }

    // Camera-mounted candles keep their warm highlights through every camera cut.
    static Texture3D CandleFinish(bool brass)
    {
        const int n=128;
        using var map=new SKBitmap(n,n);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float u=x/(n-1f),v=y/(n-1f);
            float side=Cos(Tau*(u-.75f));
            float shine=Pow(Max(0,Cos(Tau*(u-.68f))),36);
            float rim=Pow(Max(0,Cos(Tau*(u-.90f))),64);
            float t=brass
                ? .23f+.14f*side+.55f*shine+.38f*rim
                    +.59f*Exp(-600*(v-.32f)*(v-.32f))+.42f*Exp(-720*(v-.77f)*(v-.77f))
                : .16f+.34f*side+.16f*shine+.09f*rim+.44f*(1-v);
            var dark=brass?new V(44,10,3):new V(122,104,94);
            var mid=brass?new V(205,95,15):new V(231,214,190);
            var light=brass?new V(255,236,146):new V(255,249,233);
            t=Math.Clamp(t,0,1);
            var c=t<.5f?V.Lerp(dark,mid,t*2):V.Lerp(mid,light,2*t-1);
            c=c*c/255;
            map.SetPixel(x,y,new SKColor((byte)c.X,(byte)c.Y,(byte)c.Z));
        }
        using var image=SKImage.FromBitmap(map);
        return Texture3D.FromImage(image);
    }

    static Mesh3D MeltedRim()=>Grid(40,4,(u,v)=>{
        float angle=u*Tau;
        float drop=Pow(Max(0,Cos(angle*5+.7f)),9)*(.5f+.35f*Sin(angle*3));
        float radius=v==0?.68f:v==1?.98f:1.025f+.055f*Sin(PI*v);
        float top=1+.045f*Sin(angle*3)+.03f*Cos(angle*7);
        float y=v==0?.92f:top-(v-.25f)*(.26f+drop);
        return new V(radius*Cos(angle),y,radius*Sin(angle));
    });

    // Feather both sides of the curved flame, including its tip. Keep geometry
    // wider than luminous center so low-resolution edges fade before silhouette.
    static Texture3D FlameFalloff()
    {
        const int n=128;
        using var map=new SKBitmap(n,n,SKColorType.Rgba8888,SKAlphaType.Unpremul);
        for(int x=0;x<n;x++){
            float front=Abs(Sin(Tau*x/(n-1)));
            for(int y=0;y<n;y++){
                float v=y/(n-1f);
                float t=Math.Clamp((front-.34f)*1.65f,0,1);
                float a=t*t*(3-2*t)*Min(1,v*4)*Min(1,(1-v)*12);
                map.SetPixel(x,y,new SKColor(255,255,255,(byte)(255*a)));
            }
        }
        using var image=SKImage.FromBitmap(map);
        return Texture3D.FromImage(image);
    }

    void BuildMixer(World3DGl w)
    {
        int Add(Mesh3D mesh,V color,int count=1)
        {
            int id=w.Add(mesh,color,count);
            w.SetSurface(id,unlit:true,receivesShadow:false,castsShadow:false);
            for(int j=0;j<count;j++)poses.Add(M.Identity);
            return id;
        }

        var wax=Mesh3D.LatheSmooth([(0,-1),(.93f,-1),(1,-.94f),(1,.89f),(.91f,1),(.72f,.97f),(.45f,.87f),(0,.86f)],28);
        var flame=Mesh3D.LatheSmooth([(0,0),(.7f,.04f),(1,.19f),(.96f,.38f),(.74f,.62f),(.44f,.83f),(.22f,.96f),(0,1)],24);
        var baseRing=Mesh3D.Lathe([(0,-1),(.78f,-1),(.84f,-.8f),(.81f,-.62f),
            (.45f,-.52f),(.38f,-.23f),(.68f,-.02f),(.95f,.5f),(1,.8f),
            (.96f,1),(.86f,.97f),(.72f,.5f),(0,.5f)],28);
        const float waxBrightness=.65f;
        strip=Add(wax,new V(.84f,.81f,.78f)*waxBrightness,6);
        w.SetMap(strip,World3DGl.Map.Base,CandleFinish(false),false);
        int brass=Add(baseRing,new(.92f,.79f,.55f),6);
        w.SetMap(brass,World3DGl.Map.Base,CandleFinish(true),false);
        Add(Pole,new(.026f,.009f,.005f),6);
        var feather=FlameFalloff();

        void Flame(V color)
        {
            int id=Add(flame,color,6);
            w.SetMap(id,World3DGl.Map.Base,feather,false);
            w.SetSurface(id,unlit:true,receivesShadow:false,castsShadow:false,alphaBlend:true);
        }

        Flame(new(1.35f,.33f,.018f));
        Flame(new(1.5f,1.27f,.61f));
        Add(MeltedRim(),new V(.98f,.89f,.74f)*waxBrightness,6);
        Add(Ellipsoid,new(1,.71f,.32f),6);
        if(withFire)for(int i=0;i<6;i++){
            int handle=w.AddGlow(new(0,.31f,.8f),new(Amber,.33f,.062f,23),strip+18+i);
            if(i==0)flameGlow=handle;
            // Cars uses soft, non-additive particles for soot. Build once per world.
            for(int j=0;j<Puffs;j++){
                int k=i*Puffs+j;
                smoke[k]=w.AddParticles(default,new(10,new(.00046f),default,new(.0015f,.001f,.0015f),
                    default,.58f,.0018f,.0044f,new(.14f,.13f,.12f,.19f),Aspect:1.24f,Seed:(uint)(47+k*37)));
                w.SetParticleState(smoke[k],default,0,0);
            }
        }
    }

    internal void ToggleCredits()
    {
        if(playing)return;
        showCredits=!showCredits;
        UpdateCredits();
    }

    internal void ToggleChannel(int ch)
    {
        if(!ShowChannels)return;
        muted[ch]=!muted[ch];
        if(withSound)output.Channel(ch).IsMuted=muted[ch];
        levels[ch]=0;
        if(withFire&&muted[ch]){
            extinguishedAt[ch]=clock;
            smoking[ch]=true;
        }
        UpdateCredits();
    }

    public void Tap(float x,float y)
    {
        if(!playing && (showCredits || (y>.90f && x<Min(.27f,.12f/aspect)))){
            ToggleCredits();
            return;
        }
        float part=(x-PanelLeft)/PanelWidth;
        if(withCandles && playing && part>=0 && part<1 && y>=TapTop && y<TapBottom){
            ToggleChannel((int)(part*6));
            return;
        }
        ToggleShow();
    }

    void WickSmoke(int channel,float x,float scale,in M panel,in M camera)
    {
        float elapsed=clock-extinguishedAt[channel];
        bool active=playing&&muted[channel]&&elapsed<PuffLife+(Puffs-1)*PuffDelay;
        for(int j=0;j<Puffs;j++){
            int id=smoke[channel*Puffs+j];
            float t=elapsed-j*PuffDelay;
            if(!active||t>=PuffLife){
                World.SetParticleState(id,default,0,0);
                continue;
            }
            if(t<0)continue;
            float age=t/PuffLife;
            float curl=age*(8*Sin(7*t+channel*1.8f+j*.4f)+5*Sin(3*t+channel));
            float rise=60*age-13*age*age;
            var wick=V.Transform(new V(x+curl,-41+rise,0),panel);
            // Particle size is in world units. Place along the wick ray so the
            // plume follows camera cuts and grows in proportion to candle width.
            float depth=Math.Clamp(.00037f/(scale*(1+age*1.45f)),.16f,.96f);
            var pos=V.Transform(wick*depth,camera);
            float density=Min(1,t*20)*(1-age)*(1-age);
            World.SetParticleState(id,pos,t,density);
        }
        smoking[channel]=active;
    }

    void Mixer(M[] a)
    {
        float height=2*Tan(Camera.FovDeg*PI/360);
        float width=height*aspect;
        float s=PanelWidth*width/384;
        var camera=M.CreateWorld(Camera.Position,V.Normalize(Camera.LookAt-Camera.Position),V.UnitY);
        var hide=M.CreateScale(.0001f)*M.CreateTranslation(0,0,2)*camera;
        Array.Fill(a,hide,strip,42);
        var panel=M.CreateScale(s)*M.CreateTranslation((PanelLeft-.5f)*width,height*(.5f-PanelTop)-s*FlameRoom,-1);
        var mount=panel*camera;
        for(int i=0;i<6;i++){
            float x=32+64*i;
            if(smoking[i])WickSmoke(i,x,s,panel,camera);
            if(!playing)continue;
            float level=Sqrt(Min(1,levels[i]*1.38f));
            float wobble=Sin(clock*14+i*3.4f)+.36f*Sin(clock*23+i);
            float h=1.3f*(12+level*55+1.7f*wobble);
            var tilt=M.CreateRotationZ(.095f*wobble)*M.CreateTranslation(x,-43,0)*mount;
            a[strip+i]=Place(new(x,-60,0),10,14,10)*mount;
            a[strip+30+i]=Place(new(x,-60,0),10,14,10,i*1.7f)*mount;
            a[strip+6+i]=Place(new(x,-75,0),15,5,15)*mount;
            a[strip+12+i]=Place(new(x,-45,0),.98f,7,.98f)*mount;
            if(withFire&&!muted[i]){
                a[strip+18+i]=M.CreateScale(6.6f+level*2.9f,h,4.7f)*tilt;
                a[strip+24+i]=M.CreateScale(4.4f,h*.64f,2.7f)*M.CreateTranslation(0,.4f,3.1f)*tilt;
                a[strip+36+i]=Place(new(x,-47,0),8,2,8)*mount;
            }
            fire[i]=new(1,.41f,.08f,muted[i]?0:.27f+level*.55f);
        }
        if(playing&&withFire)World.SetGlowTints(flameGlow,fire);
    }
}
