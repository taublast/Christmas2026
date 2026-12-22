using System.Numerics;
namespace Christmas;

sealed partial class Card
{
    readonly Dictionary<Mesh3D,Mesh3D> distantTrees=[];
    readonly List<(int first,int count,int template,float distance)> lodGroups=[];
    static readonly Mesh3D DistantBranch=Needles(distant:true);
    static readonly Mesh3D DistantCollar=Mesh3D.Lathe([(0,-.13f),(.3f,-.13f),(.27f,.13f),(0,.13f)],6);
    static readonly Mesh3D DistantHook=Mesh3D.LatheSmooth(Enumerable.Range(0,4)
        .Select(i=>(1+.12f*MathF.Cos(i*MathF.Tau/3),.12f*MathF.Sin(i*MathF.Tau/3))).ToArray(),7);
    static readonly Mesh3D DistantBulb=Mesh3D.LatheSmooth([(0,-1),(.93f,-.42f),(.93f,.42f),(0,1)],5);
    static readonly Mesh3D DistantBall=Mesh3D.LatheSmooth(Enumerable.Range(0,8)
        .Select(i=>(MathF.Max(0,MathF.Sin(i*MathF.PI/7)),-MathF.Cos(i*MathF.PI/7))).ToArray(),12);

    void RegisterDetail(World3DGl world,Mesh3D mesh,Vector3 color,bool shine,int firstId,int count)
    {
        bool tree=distantTrees.TryGetValue(mesh,out var proxy);
        bool needles=mesh==Branch||mesh==Sprig;
        if(needles)proxy=DistantBranch;
        if(mesh==Bulb)proxy=DistantBulb;
        if(mesh==Collar)proxy=DistantCollar;
        if(mesh==Hook)proxy=DistantHook;
        if(mesh==Ball)proxy=DistantBall;
        if(proxy==null)return;
        bool bauble=mesh==Ball&&(color==Gold||color==Ruby||color==Violet);
        bool brass=mesh==Hook||mesh==Collar;
        int template=world.Add(proxy,color,metallic:bauble?BaubleMetallic:brass?.36f:0,
            roughness:bauble?BaubleRoughness:brass?.22f:.73f,coat:bauble?1:brass?.65f:0);
        world.SetSurface(template,unlit:shine,doubleSided:needles||mesh==Ball,castsShadow:false,
            receivesShadow:!tree,reflection:bauble?1:0);
        if(bauble){world.SetReceiver(template,false,1);ApplyBaubleGlow(world,template,color);}
        world.SetVisible(template,false);
        poses.Add(Matrix4x4.Identity);
        lodGroups.Add((firstId,count,template,tree?14:needles?7:8));
    }

    void ApplyDetail(World3DGl world)
    {
        foreach(var group in lodGroups){
            float far=group.distance*Quality.Lod/50f;
            for(int j=group.first;j<group.first+group.count;j++){
                if(Quality.Lod==100)world.ClearDistantLod(j);
                else world.SetDistantLod(j,group.template,far*.92f,far);
            }
        }
    }
}
