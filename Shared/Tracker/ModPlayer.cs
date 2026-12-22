using System.Collections.Concurrent;
using DrawnUi.Audio;

namespace TrackerBlazor.Tracker;

/// <summary>
/// Plays a <see cref="ModSong"/> on the audio output's own channels, one song channel per output channel: notes,
/// pitch and volume effects go through Channel.Play / Speed / NoteVolume / Pan, so the app's per-channel volume,
/// pan, mute and solo apply on top. The song's clock is an audio generator: ticks are counted in output frames,
/// on the audio side, never on the UI timer.
/// </summary>
public sealed class ModPlayer : IDisposable
{
    const double AmigaClock = 7093789.2; // PAL Paula clock

    static readonly int[] Sine =
    [
        0, 24, 49, 74, 97, 120, 141, 161, 180, 197, 212, 224, 235, 244, 250, 253,
        255, 253, 250, 244, 235, 224, 212, 197, 180, 161, 141, 120, 97, 74, 49, 24,
    ];

    sealed class Voice
    {
        public Instrument? Instrument;
        public int Period, Target, PortaSpeed, Volume, Finetune, Offset;
        public int VibratoPos, VibratoSpeed, VibratoDepth, TremoloPos, TremoloSpeed, TremoloDepth;
        public int LoopRow, LoopCount;
        public Cell Cell;
        public int PeriodOut, VolumeOut;
    }

    readonly Audio _audio;
    readonly AudioGenerator _clock;
    readonly ConcurrentQueue<Action> _commands = new();
    Voice[] _voices = [];
    ModSong? _song;
    volatile bool _running, _paused;
    int _speed, _bpm, _tick, _delay;
    int _nextOrder = -1, _nextRow = -1;
    double _untilTick;

    /// <summary>What the song plays now, for the screen (written on the audio side).</summary>
    public volatile int Order, Pattern, Row, Speed, Bpm;
    /// <summary>A note started on a channel: its volume 0..1, for a level meter (the UI fades it).</summary>
    public readonly float[] Hits = new float[AudioLimits.MaxChannels];

    public ModSong? Song => _song;

    public bool IsPlaying => _running && !_paused;

    public ModPlayer(Audio audio)
    {
        _audio = audio;
        _clock = audio.Generator(AudioLayout.Mono, Clock);
    }

    /// <summary>Loads a song (stopped, at its start); its channels get the Amiga's L R R L panning.</summary>
    public void Load(ModSong song) => Run(() =>
    {
        StopVoices();
        _song = song;
        _voices = new Voice[song.Channels];
        for (var i = 0; i < song.Channels; i++)
        {
            _voices[i] = new Voice();
            var channel = _audio.Channel(i);
            channel.IsReserved = true;
            channel.Pan = (i % 4 is 0 or 3) ? -0.6f : 0.6f;
        }
        Rewind();
    });

    public void Play()
    {
        _paused = false;
        _audio.Resume();
        Run(() => _running = _song != null);
    }

    /// <summary>Freezes the sound where it is; Play goes on from there.</summary>
    public void Pause()
    {
        _paused = true;
        _audio.Pause();
    }

    public void Stop()
    {
        _paused = false;
        _audio.Resume();
        Run(() =>
        {
            _running = false;
            StopVoices();
            Rewind();
        });
    }

    /// <summary>Jumps to an entry of the order list (the next or previous pattern).</summary>
    public void Jump(int order) => Run(() =>
    {
        if (_song == null)
            return;
        StopVoices();
        Start(Math.Clamp(order, 0, _song.Order.Length - 1), 0);
    });

    void Run(Action command)
    {
        _commands.Enqueue(command);
        if (!_audio.IsRunning)
            Drain(); // no output yet (the browser before a tap): apply now, nothing plays meanwhile
    }

    void Drain()
    {
        lock (_commands)
            while (_commands.TryDequeue(out var command))
                command();
    }

    void Rewind()
    {
        _speed = 6;
        _bpm = 125;
        Start(0, 0);
    }

    void Start(int order, int row)
    {
        Order = order;
        Pattern = _song!.Order[order];
        Row = row;
        Speed = _speed;
        Bpm = _bpm;
        _tick = 0;
        _delay = 0;
        _untilTick = 0;
        foreach (var v in _voices)
            v.LoopRow = v.LoopCount = 0;
    }

    void StopVoices()
    {
        for (var i = 0; i < _voices.Length; i++)
        {
            _audio.Channel(i).Stop();
            Hits[i] = 0;
        }
    }

    /// <summary>The generator: draws no sound, counts frames, runs the ticks that fall in this buffer.</summary>
    void Clock(Span<float> buffer)
    {
        if (Monitor.TryEnter(_commands))
        {
            try
            {
                while (_commands.TryDequeue(out var command))
                    command();
            }
            finally
            {
                Monitor.Exit(_commands);
            }
        }
        if (!_running || _song == null)
            return;
        var left = (double)buffer.Length;
        var rate = Math.Max(1, _audio.SampleRate);
        while (left >= _untilTick)
        {
            left -= _untilTick;
            Tick();
            _untilTick = rate * 2.5 / _bpm; // ProTracker: a tick lasts 2.5 / BPM seconds
        }
        _untilTick -= left;
    }

    void Tick()
    {
        var song = _song!;
        if (_tick == 0 && _delay == 0)
            ReadRow(song);
        else
            for (var i = 0; i < _voices.Length; i++)
                Effects(i, _voices[i], song);
        for (var i = 0; i < _voices.Length; i++)
            Output(i, _voices[i]);

        if (++_tick < _speed)
            return;
        _tick = 0;
        if (_delay > 0 && --_delay > 0)
            return;
        Advance(song);
    }

    void ReadRow(ModSong song)
    {
        for (var i = 0; i < _voices.Length; i++)
        {
            var v = _voices[i];
            var cell = song[Pattern, Row, i];
            v.Cell = cell;
            if (cell.Instrument > 0 && song.Instruments[cell.Instrument] is { } instrument)
            {
                v.Instrument = instrument;
                v.Volume = instrument.Volume;
                v.Finetune = instrument.Finetune;
            }
            var effect = cell.Effect;
            var x = cell.Param >> 4;
            var y = cell.Param & 15;
            if (effect == 0xE && x == 5)
                v.Finetune = (sbyte)(y << 4) >> 4;
            if (cell.Period > 0)
            {
                if (effect is 3 or 5)
                    v.Target = cell.Period;
                else if (!(effect == 0xE && x == 0xD && y > 0)) // note delay: starts on its tick
                    Trigger(i, v, cell.Period);
            }
            switch (effect)
            {
                case 3:
                    if (cell.Param > 0) v.PortaSpeed = cell.Param;
                    break;
                case 4:
                    if (x > 0) v.VibratoSpeed = x;
                    if (y > 0) v.VibratoDepth = y;
                    break;
                case 7:
                    if (x > 0) v.TremoloSpeed = x;
                    if (y > 0) v.TremoloDepth = y;
                    break;
                case 8:
                    _audio.Channel(i).Pan = cell.Param / 127.5f - 1f;
                    break;
                case 0xB:
                    _nextOrder = cell.Param;
                    if (_nextRow < 0) _nextRow = 0;
                    break;
                case 0xC:
                    v.Volume = Math.Min(cell.Param, 64);
                    break;
                case 0xD:
                    _nextRow = x * 10 + y;
                    if (_nextOrder < 0) _nextOrder = Order + 1;
                    break;
                case 0xE:
                    switch (x)
                    {
                        case 1: v.Period = Math.Max(113, v.Period - y); break;
                        case 2: v.Period = Math.Min(856, v.Period + y); break;
                        case 6:
                            if (y == 0) v.LoopRow = Row;
                            else if (v.LoopCount == 0) { v.LoopCount = y; _nextRow = v.LoopRow; _nextOrder = Order; }
                            else if (--v.LoopCount > 0) { _nextRow = v.LoopRow; _nextOrder = Order; }
                            break;
                        case 8: _audio.Channel(i).Pan = y / 7.5f - 1f; break;
                        case 0xA: v.Volume = Math.Min(64, v.Volume + y); break;
                        case 0xB: v.Volume = Math.Max(0, v.Volume - y); break;
                        case 0xC: if (y == 0) v.Volume = 0; break;
                        case 0xE: _delay = y + 1; break;
                    }
                    break;
                case 0xF:
                    if (cell.Param is > 0 and < 32) _speed = cell.Param;
                    else if (cell.Param >= 32) _bpm = cell.Param;
                    Speed = _speed;
                    Bpm = _bpm;
                    break;
            }
            v.PeriodOut = v.Period;
            v.VolumeOut = v.Volume;
        }
    }

    void Trigger(int channel, Voice v, int period)
    {
        v.Period = v.Target = period;
        v.VibratoPos = v.TremoloPos = 0;
        if (v.Instrument == null)
            return;
        var start = 0;
        if (v.Cell.Effect == 9)
        {
            if (v.Cell.Param > 0) v.Offset = v.Cell.Param * 256;
            start = v.Offset;
        }
        _audio.Channel(channel).Play(v.Instrument.Sound, new Note {
            Volume = v.Volume / 64f,
            Speed = SpeedOf(v, period),
            Start = start
        });
        Hits[channel] = v.Volume / 64f;
    }

    void Effects(int i, Voice v, ModSong song)
    {
        var cell = v.Cell;
        var x = cell.Param >> 4;
        var y = cell.Param & 15;
        v.PeriodOut = v.Period;
        v.VolumeOut = v.Volume;
        switch (cell.Effect)
        {
            case 0 when cell.Param != 0:
                var semis = (_tick % 3) switch { 1 => x, 2 => y, _ => 0 };
                v.PeriodOut = (int)Math.Round(v.Period / Math.Pow(2, semis / 12.0));
                break;
            case 1: v.Period = v.PeriodOut = Math.Max(113, v.Period - cell.Param); break;
            case 2: v.Period = v.PeriodOut = Math.Min(856, v.Period + cell.Param); break;
            case 3: Porta(v); break;
            case 4: Vibrato(v); break;
            case 5: Porta(v); Slide(v, x, y); break;
            case 6: Vibrato(v); Slide(v, x, y); break;
            case 7:
                var t = Sine[v.TremoloPos & 31] * v.TremoloDepth / 64;
                v.VolumeOut = Math.Clamp(v.Volume + ((v.TremoloPos & 32) != 0 ? -t : t), 0, 64);
                v.TremoloPos = (v.TremoloPos + v.TremoloSpeed) & 63;
                break;
            case 0xA: Slide(v, x, y); break;
            case 0xE:
                switch (x)
                {
                    case 9 when y > 0 && _tick % y == 0: Trigger(i, v, v.Period); break;
                    case 0xC when _tick == y: v.Volume = v.VolumeOut = 0; break;
                    case 0xD when _tick == y && cell.Period > 0: Trigger(i, v, cell.Period); break;
                }
                break;
        }
    }

    static void Porta(Voice v)
    {
        if (v.Target == 0)
            return;
        v.Period = v.Period < v.Target ? Math.Min(v.Target, v.Period + v.PortaSpeed) : Math.Max(v.Target, v.Period - v.PortaSpeed);
        v.PeriodOut = v.Period;
    }

    static void Vibrato(Voice v)
    {
        var d = Sine[v.VibratoPos & 31] * v.VibratoDepth / 128;
        v.PeriodOut = v.Period + ((v.VibratoPos & 32) != 0 ? -d : d);
        v.VibratoPos = (v.VibratoPos + v.VibratoSpeed) & 63;
    }

    static void Slide(Voice v, int up, int down)
    {
        v.Volume = Math.Clamp(v.Volume + (up > 0 ? up : -down), 0, 64);
        v.VolumeOut = v.Volume;
    }

    void Output(int i, Voice v)
    {
        if (v.PeriodOut <= 0)
            return;
        var channel = _audio.Channel(i);
        channel.Speed = SpeedOf(v, v.PeriodOut);
        channel.NoteVolume = v.VolumeOut / 64f;
    }

    static float SpeedOf(Voice v, int period) =>
        (float)(AmigaClock / (2.0 * Math.Max(period, 1)) / ModSong.SampleRate * Math.Pow(2, v.Finetune / 96.0));

    void Advance(ModSong song)
    {
        int order = Order, row = Row + 1;
        if (_nextOrder >= 0)
        {
            order = _nextOrder;
            row = _nextRow;
            _nextOrder = _nextRow = -1;
        }
        else if (row >= ModSong.Rows)
        {
            order++;
            row = 0;
        }
        if (row >= ModSong.Rows)
            row = 0;
        if (order >= song.Order.Length)
            order = 0; // the song starts over
        Order = order;
        Pattern = song.Order[order];
        Row = row;
    }

    public void Dispose()
    {
        _clock.Dispose();
        StopVoices();
    }
}
