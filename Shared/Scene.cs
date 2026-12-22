using System.Numerics;
using static System.MathF;
using M = System.Numerics.Matrix4x4;
using V = System.Numerics.Vector3;

namespace Christmas;
sealed partial class Card
{
    static readonly V Gold=new(.92f,.42f,.059f),Ruby=new(.49f,.006f,.016f),Pine=new(.013f,.14f,.093f),
        Ice=new(.105f,.143f,.265f),Violet=new(.21f,.043f,.34f),Amber=new(1,.54f,.15f);
    static readonly Mesh3D Cube=Mesh3D.Cuboid(1,1,1),Ball=Mesh3D.LatheSmooth(Enumerable.Range(0,13).Select(i=>(Max(0,Sin(i*PI/12)),-Cos(i*PI/12))).ToArray(),22),Branch=Needles(),
        Fir=Mesh3D.Lathe([(0,0),(1,0),(.82f,.1f),(.2f,.7f),(0,1)],13);
    static M Place(V p,float x,float y,float z,float turn=0)=>M.CreateScale(x,y,z)*M.CreateRotationY(turn)*M.CreateTranslation(p);

    readonly Dictionary<(Mesh3D mesh,V color,bool shine),List<M>> groups=[];
    readonly List<M> poses=[];
    Random rng=new(1225);

    float R()=>rng.NextSingle();

    internal bool HideNeedles;

    void Put(Mesh3D mesh,V rgb,M m,bool shine=false)
    {
        if(!groups.TryGetValue((mesh,rgb,shine),out var list)) groups[(mesh,rgb,shine)]=list=[];
        list.Add(m);

    }

    int snow,flurry,sparks,first,star;
    Vector4[] twinkle;
    static readonly V Tip=new(0,5.96f,0);

    private partial void CreateScene(World3DGl w)
    {
        profileRanges.Clear();lodGroups.Clear();distantTrees.Clear();
        groups.Clear();poses.Clear();rng=new(1225);
        applied=null;

        w.SetPostProcessing(new PostProcessing3D(Bloom:Quality.BloomStrength,Threshold:.8f,Contrast:1.035f,Saturation:1.12f));
        releaseBuildScratch=OperatingSystem.IsBrowser();
        Valley(w);
        if(withCandles)BuildMixer(w);
        Tree(w);
        var reflect=new List<int>{deerId,headId,antlers};
        foreach(var ((mesh,color,shine),instances) in groups)
        {
            bool jewel=color==Gold||color==Ruby||color==Violet;
            bool bauble=mesh==Ball&&jewel;
            var id=w.Add(mesh,color,instances.Count,mesh==Ribbon?.44f:bauble?BaubleMetallic:jewel?.36f:0,mesh==Ribbon?.32f:bauble?BaubleRoughness:jewel?.22f:.73f,bauble?1:jewel?.65f:0);
            int paper=Array.IndexOf(Wrapping,mesh);
            if(paper>=0||mesh==Ribbon){
                w.SetMap(id,World3DGl.Map.Base,GiftTexture(paper),false);
                if(mesh==Ribbon)w.SetSurface(id,castsShadow:false);
            }
            bool needles=mesh==Branch||mesh==Sprig;
            if(needles||crowns.Contains(mesh))profileRanges.Add((id,instances.Count,needles?1:2));
            if(crowns.Contains(mesh))w.SetSurface(id,castsShadow:false,receivesShadow:false);
            if(mesh==Collar||mesh==Hook||mesh==Bow)w.SetSurface(id,castsShadow:false);
            if(shine||needles||mesh==Ball||mesh==Pole)w.SetSurface(id,unlit:shine,doubleSided:true,castsShadow:false);
            if(mesh==Ball&&jewel){
                ApplyBaubleGlow(w,id,color);
                w.SetSurface(id,reflection:1,castsShadow:false);
                w.SetReceiver(id,false,1);
            }
            if(paper>=0||mesh==Ribbon||mesh==Cube||mesh==Bulb||mesh==Pole||mesh==Ball||needles)
                for(int j=0;j<instances.Count;j+=mesh==Branch?8:1)reflect.Add(id+j);
            poses.AddRange(instances);
            RegisterDetail(w,mesh,color,shine,id,instances.Count);
        }
        groups.Clear();
        probeIndices=reflect.ToArray();

        star=w.Add(Star(),new(1,.49f,.06f),roughness:.24f,coat:.8f);
        poses.Add(M.CreateTranslation(Tip));

        // .NET bauble at front of tree, .NET tag on front gift.
        int net=w.Add(Ball,V.One,metallic:BaubleMetallic,roughness:BaubleRoughness,coat:1);
        w.SetMap(net,World3DGl.Map.Base,NetTexture(true),false);
        w.SetSurface(net,reflection:1,castsShadow:false);
        poses.Add(M.CreateScale(NetSize)*M.CreateRotationY(NetTurn)*M.CreateTranslation(NetBall));
        int tag=w.Add(Cube,V.One,roughness:.55f);
        w.SetMap(tag,World3DGl.Map.Base,NetTexture(false),false);
        w.SetSurface(tag,castsShadow:false);
        poses.Add(netTag);
        w.AddGlow(Tip+V.UnitZ*.22f,new(Amber,.74f,2.27f));
        snow=w.AddParticles(default,new(3600,new(15,.42f,8.8f),new(.32f,-1.36f,0),
            new(.24f,.33f,.24f),default,10,.015f,.039f,new(.9f,.94f,1,.82f)));
        flurry=w.AddParticles(default,new(450,new(9,.32f,3.1f),new(-.19f,-.98f,.06f),
            new(.23f,.18f,.19f),default,12,.023f,.057f,new(1,.97f,.91f,.64f),Seed:84));
        sparks=w.AddParticles(default,new(820,new(.09f),new(0,1,0),new(3,2.9f,1.4f),
            new(0,-4,0),1.52f,.092f,.004f,new(1,.57f,.16f,1),Seed:42,Additive:true));
        lights=[new(new(-1,1,1.55f),Amber,2.1f,2.8f),new(new(1.32f,.7f,.84f),new(1,.14f,.05f),2,2.6f),
            new(new(-.55f,3,1.33f),Amber,2.7f,2.5f),
            new(new(-9.7f,1.7f,-6.35f),Amber,5.7f,6),new(new(3.42f,2.82f,2.18f),Amber,1.55f,3.96f)];
        if(!profile)ApplyLighting(w);
        activeMask=-1;
    }

    // Silvered glass. Keep only faint color in shadow so highlights follow the light and camera.
    const float BaubleMetallic=.47f, BaubleRoughness=.065f;
    static readonly Dictionary<V,Texture3D> baubleGlow=[];
    // Tune here: 0 = no glow, 1 = texture as is, higher = brighter. Bloom picks up values above 1.
    const float BaubleGlowStrength=1.5f;

    static void ApplyBaubleGlow(World3DGl world,int index,V color)
    {
#if CHRISTMAS_MSAA2

        world.SetMap(index,World3DGl.Map.Emissive,BaubleGlow(color),false);
        world.SetEmissive(index,V.One,BaubleGlowStrength);

#else

        // Older packages have matching native exports on these targets only.

#if ANDROID || (WINDOWS && !CHRISTMAS_WPF)

        var arch=System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture;
        if((OperatingSystem.IsAndroid() && arch==System.Runtime.InteropServices.Architecture.Arm64)
            || (OperatingSystem.IsWindows() && arch==System.Runtime.InteropServices.Architecture.X64))
        {
            world.SetMap(index,World3DGl.Map.Emissive,BaubleGlow(color),false);
            world.SetEmissive(index,V.One,BaubleGlowStrength);
        }

#endif

#endif
    }

    static Texture3D BaubleGlow(V color)
    {
        if(baubleGlow.TryGetValue(color,out var cached))return cached;
        const int n=8;
        using var map=new SKBitmap(n,n);
        var tint=V.Normalize(color+new V(.02f));
        for(int y=0;y<n;y++){
            var c=tint*(.05f+.06f*(1-y/(n-1f)));
            var pixel=new SKColor((byte)(255*c.X),(byte)(255*c.Y),(byte)(255*c.Z));
            for(int x=0;x<n;x++)map.SetPixel(x,y,pixel);
        }
        using var image=SKImage.FromBitmap(map);
        return baubleGlow[color]=Texture3D.FromImage(image);
    }

    bool releaseBuildScratch;

    bool Portrait=>aspect<1.04f;

    private partial void Animate(SkiaWorld3D scene,float elapsed)
    {
        if(releaseBuildScratch){
            releaseBuildScratch=false;
            // Exercise playback paths under browser splash. Without this pass,
            // early frames can block Web Audio longer than its 200 ms queue.
            // Only calculate poses. No drawing, tracker advance or audio start.
            if(!playing){
                int savedRow=lastRow;
                playing=true;
                try {
                    // 230 iterations still left a ~90 ms update at playback
                    // frame 329 in .NET 10 Chrome tests, including fixed shots.
                    const int warmupFrames=600;
                    for(int i=0;i<warmupFrames;i++){
                        lastRow=i%3*64;
                        Shot(scene.World);
                        if(i<72){
                            poses.CopyTo(scene.Transforms);
                            AnimatePowder(scene.Transforms,M.Identity,.32f+i/60f);
                        }
                        if(withCandles)Mixer(scene.Transforms);
                    }
                } finally {
                    lastRow=savedRow;
                    playing=false;
                }
            }
            GC.Collect();
        }
        var w=scene.World;
        if(profile)BeginProfile(w);
        else if(applied!=Quality)ApplyLighting(w);
        if(profile && (mask&128)!=0 && samplesInMode>1)return;
        var a=scene.Transforms;
        poses.CopyTo(a);
        var motion=NeckMotion()*M.CreateRotationX(.011f*Sin(clock*1.8f));
        M.Invert(poses[deerId],out var inverse);
        var headMotion=inverse*motion*poses[deerId];
        float blink=1-Math.Clamp(MathF.Abs((clock+1.43f)%4.63f-2.315f)/.113f,0,1);
        AnimatePowder(a,headMotion,clock-shakeStart);
        for(int j=deerId;j<eyes+10;j++){
            if(j>=snowBase&&j<eyes)continue;
            if(blink>0&&j>=eyes){
                var joint=M.CreateTranslation(0,-.247f,0)*M.CreateScale(1,1-.95f*blink,1)*M.CreateTranslation(0,.247f,0);
                if(j>=eyes+8)joint=M.CreateTranslation(0,-.012f*blink,.003f*blink);

                a[j]=poses[j]*inverse*joint*a[deerId];
            }
            if(j>=headId&&j!=bodyFur)a[j]*=headMotion;
        }

        float h=Portrait?Max(15.1f,8.12f/aspect):Max(8.8f,11.3f/aspect);
        float x=Portrait?1.95f:1.62f;
        float y=Portrait?h*.269f:2.85f;
        float zoom=Sin(Min(1,burst/3)*PI);
        float z=9.62f-zoom*.48f;
        float sway=.51f*Sin(clock*.31f)+zoom*.82f;
        var rotation=M.CreateRotationY(-orbit+.087f*Sin(clock*.36f));
        scene.Camera=new(V.Transform(new V(x+sway,Portrait?2.82f:2.62f,z),rotation),V.Transform(new V(x,y,0),rotation),360/PI*Atan(h/(19.24f*cameraZoom)),.08f,140);
        scene.SimulationTime=clock;
        Shot(w);
        if(withCandles)Mixer(a);
        if(profile)FilterScene(a);
        if(HideNeedles){var gone=M.CreateTranslation(0,0,1000);foreach(var range in profileRanges)if(range.bit==1)Array.Fill(a,gone,range.first,range.count);}
        a[star]=M.CreateRotationY(-orbit+.42f*Sin(clock)+Tau*Min(1,burst/1.65f))*M.CreateTranslation(Tip);
        for(int i=0;i<twinkle.Length;i++){
            float t=.43f+.23f*Sin(i*21.8f+clock*3.2f)+.13f*Cos(i+clock*4.6f);
            float peak=Max(0,1-Abs(i/(float)twinkle.Length-burst*.95f)*8);
            twinkle[i]=new(1,.49f,.13f,t+peak*2+chime*Max(0,Cos(i*.04f-clock*4))+.33f*pulse);
        }
        w.SetGlowTints(first,twinkle);
        w.SetParticleState(snow,new V(-2.5f,9.4f,-1.15f),clock,(mask&256)!=0?0:Quality.Snow*.01f);
        w.SetParticleState(flurry,new V(1.9f,8.7f,3.7f),clock,(mask&256)!=0?0:Quality.Snow*.01f);
        w.SetParticleState(sparks,Tip,clock,Min(1,Max(0,2.1f-burst)*1.55f));
    }
}
