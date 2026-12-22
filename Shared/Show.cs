using TrackerBlazor.Tracker;
using static System.MathF;
using V=System.Numerics.Vector3;
using M=System.Numerics.Matrix4x4;
namespace Christmas;

sealed partial class Card
{
    DrawnUi.Audio.Audio output;
    DrawnUi.Audio.AudioGenerator? visualClock;
    const int AheadMs=200;
    const int Slots=64;
    readonly float[] pendingHits=new float[Slots*6],audibleHits=new float[6];
    readonly int[] pendingRows=new int[Slots];
    readonly long[] due=new long[Slots];
    long samples;
    int head,tail,audibleRow;

    // Browser mixes ahead. Delay tracker events in sample time, including across pause/resume.
    void SyncVisuals(Span<float> mono)
    {
        int slot=tail%Slots;
        pendingRows[slot]=player.Order*64+player.Row;
        for(int i=0;i<6;i++)pendingHits[slot*6+i]=Interlocked.Exchange(ref player.Hits[i],0);
        due[slot]=samples+output.SampleRate*AheadMs/1000;
        tail++;
        samples+=mono.Length;
        while(head<tail && (due[head%Slots]<=samples || tail-head>=Slots)){
            int read=head++%Slots;
            audibleRow=pendingRows[read];
            for(int i=0;i<6;i++)audibleHits[i]=Max(audibleHits[i],pendingHits[read*6+i]);
        }
    }

    ModPlayer player;
    bool playing;
    float pulse,chime,rowTime;
    int lastRow=-1;
    ModSong score;
    double silentSeconds;

    const float SoundLevel=.44f;
    bool soundOn=true;

    /// <summary>Master sound switch. Music keeps playing silently, so show and candles stay in step.</summary>
    internal bool SoundOn
    {
        get=>soundOn;
        set
        {
            soundOn=value;
            if(output!=null)output.Volume=value?SoundLevel:0;
        }
    }

    void PrepareScore()
    {
        score=Carol.Arrange();
        if(!withSound)return;
        if(OperatingSystem.IsBrowser())AppContext.SetData("DrawnUi.Audio.BrowserAheadMs",AheadMs);
        output=DrawnUi.Audio.Audio.Open();
        output.Volume=soundOn?SoundLevel:0;
        player=new(output);
        player.Load(score);
        if(OperatingSystem.IsBrowser())visualClock=output.Generator(DrawnUi.Audio.AudioLayout.Mono,SyncVisuals);
    }

    public void ToggleShow()
    {
        playing=!playing;
        AnimateScroller();
        UpdateCredits();
        if(profile){step=samplesInMode=0;activeMask=-1;}
        if(playing)player?.Play();
        else {player?.Pause();burst=20;}
    }

    public override void OnDisposing()
    {

        visualClock?.Dispose();
        player?.Dispose();
        output?.Dispose();
        base.OnDisposing();
        Add3dSettings.RenderScale=previousScale;
    }

    void Music(float dt)
    {
        pulse*=Exp(-8*dt);chime*=Exp(-5*dt);
        if(!playing)return;
        if(!withSound)silentSeconds=(silentSeconds+dt)%(score.Order.Length*64*.12);
        int row=!withSound?(int)(silentSeconds/.12):visualClock!=null?audibleRow:player.Order*64+player.Row;
        for(int i=0;i<levels.Length;i++){
            float hit=0;
            if(withSound)hit=Interlocked.Exchange(ref (visualClock==null?player.Hits:audibleHits)[i],0);
            else if(row!=lastRow){
                var cell=score[score.Order[row/64],row%64,i];
                if(cell.Period>0)hit=(cell.Effect==12?cell.Param:score.Instruments[cell.Instrument]?.Volume??0)/64f;
            }
            levels[i]=muted[i]?0:Max(hit,levels[i]*Exp(-8*dt));
            if(levels[i]<.002f)levels[i]=0;
        }
        pulse=levels[3];
        chime=levels[0];

        if(row!=lastRow){
            if(row==192||row==240)burst=0;
            lastRow=row;
            rowTime=0;
        }else rowTime=Min(rowTime+dt,.12f);
    }

    internal int ForceSection=-1;internal float ForceU;

    void Shot(World3DGl w)
    {
        int section=playing?Math.Max(0,lastRow)/64:3;
        float u=(Math.Max(0,lastRow)%64+rowTime/.12f)/64;
        if(profile){section=playing?0:3;u=.45f;}
        if(ForceSection>=0){section=ForceSection;u=ForceU;}
        V eye=default,look=default;
        float angle=16,blur=5;
        if(section==0){
            eye=new(3.68f-1.35f*u,2.19f-.2f*u,9.08f);
            look=new(Portrait?2.37f:2.09f,2.08f+.11f*u,1.67f);
            angle=(Portrait?21:9.7f)+3*u;
            blur=7.2f;
        }else if(section==1){
            eye=new(4.6f-u*2.7f,1.31f+.54f*u,8.27f);
            look=new(1.6f,1.64f+.47f*u,.35f);
            angle=Portrait?48:31;
            blur=3;
        }else if(section==2){
            float turn=1.13f-u*1.58f;
            eye=Rad(turn)*6.14f+V.UnitY*(1.24f+u*3.99f);
            look=Rad(turn)*1.1f*(1-u)+V.UnitY*(1.37f+4.59f*u);
            angle=Portrait?29:19;
            blur=7.2f;
        }
        if(section!=3){
            Camera=new(eye,look,angle,.09f,140);
        }
        w.SetPostProcessing((mask&32)!=0?null:new PostProcessing3D(Bloom:Quality.BloomStrength,Threshold:.79f,
            // Include foreground type and tree in focus. Soften distant forest and cabins.
            FocusDistance:section==3?6:V.Distance(eye,look),FocusRange:section switch {3=>3.6f,1=>3,_=>1.35f},
            BlurPixels:(mask&512)!=0?0:blur*Quality.Focus*.01f,Contrast:1.035f,Saturation:1.1f));
    }
}
