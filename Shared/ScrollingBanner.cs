namespace Christmas;

// Adapted from Nick Kovalsky's Sandbox/SomeFun/ScrollingBanner.cs (DrawnUI 53f8d0424).
// Preserve FUN's measured point distance, linear animator and viewport scrolling.
internal sealed class ScrollingBanner : SkiaScrollLooped
{
    public ScrollingBanner()
    {
        ScrollType = ViewportScrollType.None;
    }

    private SkiaValueAnimator _animator;

    public override void OnParentVisibilityChanged(bool newvalue)
    {
        if (!newvalue)
        {
            StopAnimators();
        }

        base.OnParentVisibilityChanged(newvalue);
        if(newvalue&&playing)StartBanner();
    }

    public override void OnDisposing()
    {
        StopAnimators();

        _animator?.Dispose();

        base.OnDisposing();
    }

    private void StopAnimators()
    {
        _animator?.Stop();
    }

    double distance,offset,speed;
    bool playing;

    internal void SetPlaying(bool play)
    {
        playing=play;
        SkipRendering=!play;
        StopAnimators();
        if(play)StartBanner();
    }

    protected override void OnMeasured()
    {
        base.OnMeasured();
        double amount=ContentSize.Units.Width+Viewport.Units.Width;
        if(ContentSize.Units.Width<=0||Viewport.Units.Width<=0||amount==distance)return;
        offset=distance>0?offset*amount/distance:0;
        distance=amount;
        if(playing)StartBanner();
    }

    internal void SetSpeed(double pointsPerSecond)
    {
        if(speed==pointsPerSecond)return;
        speed=pointsPerSecond;
        if(playing)StartBanner();
    }

#if ANDROID

    // DrawnUI owns timing, repeats and easing. Average 3 animator intervals to
    // absorb alternating short/long frames. Discard excess time after a stall
    // instead of skipping words. Reset when DrawnUI restarts or wraps.
    sealed class BannerAnimator(ScrollingBanner owner) : SkiaValueAnimator(owner)
    {
        long elapsed,previous,older;

#if CHRISTMAS_FRAME_TRACE

        long rawPeak,peak,total,rawTotal;
        int count,rawLong,longSteps;

#endif

        protected override bool UpdateValue(long deltaT,long deltaFromStart)
        {
            if(deltaFromStart==0){
                elapsed=previous=older=0;
                return base.UpdateValue(0,0);
            }
            long sample=Math.Clamp(deltaT,0L,50_000_000L);
            if(previous==0)previous=older=sample;
            long step=Math.Min(33_333_333L,(older+previous+sample)/3);
            older=previous;
            previous=sample;
            elapsed+=step;

#if CHRISTMAS_FRAME_TRACE

            rawPeak=Math.Max(deltaT,rawPeak);
            peak=Math.Max(step,peak);
            total+=step;
            rawTotal+=deltaT;
            if(deltaT>36_000_000)rawLong++;
            if(step>36_000_000)longSteps++;
            if(++count==240){
                double px=owner.speed*owner.RenderingScale/1e9;
                Android.Util.Log.Info("ChristmasSteps",$"n={count} speed={px*1e9:F0} rawMax={rawPeak*px:F1} max={peak*px:F1} rawLong={rawLong} long={longSteps} travel={total/(double)rawTotal:P2}");
                count=rawLong=longSteps=0;
                rawPeak=peak=total=rawTotal=0;
            }

#endif

            return base.UpdateValue(step,elapsed);
        }
    }

#endif

    void StartBanner()
    {
        if(distance<=0||speed<=0)return;
        if(_animator==null){

#if ANDROID

            _animator=new BannerAnimator(this){
                Easing=Easing.Linear,
                Repeat=-1
            };

#else

            _animator=new SkiaValueAnimator(this){
                Easing=Easing.Linear,
                Repeat=-1
            };

#endif

            _animator.OnUpdated+=value=>{
                offset=value%distance;
                ViewportOffsetX=(float)(Viewport.Units.Width-offset);
            };
        }
        StopAnimators();
        _animator.Speed=distance/(speed/1000.0);
        _animator.mValue=_animator.mMinValue=offset;
        _animator.mMaxValue=offset+distance;
        ViewportOffsetX=(float)(Viewport.Units.Width-offset);
        _animator.Start();
    }
}
