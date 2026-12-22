using System.Text;
using DrawnUi.Audio;

namespace TrackerBlazor.Tracker;

/// <summary>One cell of a pattern: a note on one channel in one row.</summary>
public readonly record struct Cell(int Period, int Instrument, int Effect, int Param)
{
    public bool IsEmpty => Period == 0 && Instrument == 0 && Effect == 0 && Param == 0;
}

/// <summary>An instrument of the song: its sound, default volume (0-64) and finetune (-8..7, eighths of a semitone).</summary>
public sealed record Instrument(string Name, Sample Sound, int Volume, int Finetune);

/// <summary>A tracker song: instruments, patterns of 64 rows, and the order they play in.</summary>
public sealed class ModSong
{
    public const int Rows = 64;
    /// <summary>The rate MOD samples are stored at: middle C (period 428) plays them at their own pitch.</summary>
    public const int SampleRate = 8363;

    public required string Title { get; init; }

    public required int Channels { get; init; }

    public required Instrument?[] Instruments { get; init; } // index 1..31; 0 = none

    public required Cell[][] Patterns { get; init; }         // [pattern][row * Channels + channel]

    public required int[] Order { get; init; }

    public Cell this[int pattern, int row, int channel] => Patterns[pattern][row * Channels + channel];

    /// <summary>Reads a ProTracker module (M.K., FLT4, xCHN, xxCH). Throws on anything else.</summary>
    public static ModSong Load(byte[] data)
    {
        if (data.Length < 1084)
            throw new InvalidDataException("too short for a MOD file");
        var tag = Encoding.ASCII.GetString(data, 1080, 4);
        var channels = tag switch
        {
            "M.K." or "M!K!" or "FLT4" or "4CHN" => 4,
            "FLT8" => 8,
            _ when tag[1..] == "CHN" && char.IsDigit(tag[0]) => tag[0] - '0',
            _ when tag[2..] == "CH" && char.IsDigit(tag[0]) && char.IsDigit(tag[1]) => int.Parse(tag[..2]),
            _ => throw new InvalidDataException($"not a supported MOD ({tag})"),
        };
        var length = Math.Clamp((int)data[950], 1, 128);
        var order = new int[length];
        var patternCount = 0;
        for (var i = 0; i < 128; i++)
            patternCount = Math.Max(patternCount, data[952 + i] + 1);
        for (var i = 0; i < length; i++)
            order[i] = data[952 + i];

        var patterns = new Cell[patternCount][];
        var at = 1084;
        for (var p = 0; p < patternCount; p++)
        {
            var cells = patterns[p] = new Cell[Rows * channels];
            for (var i = 0; i < cells.Length; i++, at += 4)
            {
                if (at + 4 > data.Length)
                    break;
                byte a = data[at], b = data[at + 1], c = data[at + 2], d = data[at + 3];
                cells[i] = new Cell(((a & 0x0F) << 8) | b, (a & 0xF0) | (c >> 4), c & 0x0F, d);
            }
        }

        var instruments = new Instrument?[32];
        for (var s = 0; s < 31; s++)
        {
            var h = 20 + s * 30;
            var name = Text(data, h, 22);
            var frames = Word(data, h + 22) * 2;
            var finetune = (sbyte)((data[h + 24] & 0x0F) << 4) >> 4;
            var volume = Math.Min((int)data[h + 25], 64);
            var loopStart = Word(data, h + 26) * 2;
            var loopLength = Word(data, h + 28) * 2;
            var available = Math.Max(0, Math.Min(frames, data.Length - at));
            if (available > 0)
            {
                var pcm = new float[available];
                for (var i = 0; i < available; i++)
                    pcm[i] = (sbyte)data[at + i] / 128f;
                var sound = Sample.FromFrames(pcm, AudioLayout.Mono, SampleRate);
                if (loopLength > 2 && loopStart < available)
                    sound = sound.WithLoop(Loop.Forward(loopStart, Math.Min(loopStart + loopLength, available)));
                instruments[s + 1] = new Instrument(name, sound, volume, finetune);
            }
            at += frames;
        }

        return new ModSong {
            Title = Text(data, 0, 20),
            Channels = channels,
            Instruments = instruments,
            Patterns = patterns,
            Order = order
        };
    }

    static int Word(byte[] d, int at) => (d[at] << 8) | d[at + 1];

    static string Text(byte[] d, int at, int length)
    {
        var s = Encoding.Latin1.GetString(d, at, length);
        var zero = s.IndexOf('\0');
        return (zero < 0 ? s : s[..zero]).Trim();
    }

    static readonly string[] Names = ["C-", "C#", "D-", "D#", "E-", "F-", "F#", "G-", "G#", "A-", "A#", "B-"];

    /// <summary>"C-3" for a period, "---" for none (ProTracker's octaves 1-3, finetune 0).</summary>
    public static string NoteName(int period)
    {
        if (period == 0)
            return "---";
        var semis = (int)Math.Round(12 * Math.Log2(856.0 / period)); // 856 = C-1
        semis = Math.Max(0, semis);
        return Names[semis % 12] + (1 + semis / 12);
    }

    /// <summary>The period of a note: semitones above C-1.</summary>
    public static int Period(int semitonesAboveC1) => (int)Math.Round(856 / Math.Pow(2, semitonesAboveC1 / 12.0));
}
