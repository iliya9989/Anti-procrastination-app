using System.IO;
using System.Media;

namespace FocusRocket.App.Platform;

public enum Signal { Arrived, Warning, Broken, Rest, Back }

/// <summary>The signals chosen in the mockup, built from simple waves: no sound files are needed.</summary>
public sealed class Sounds
{
    const int Rate = 44100;
    enum Wave { Square, Saw, Noise }
    readonly record struct Note(double From, double Start, double Length, Wave Wave, double Gain, double To = 0);

    static readonly Dictionary<Signal, Note[]> Notes = new()
    {
        [Signal.Arrived] = [new(262, 0, .45, Wave.Saw, .25, 1047), new(1047, .45, .12, Wave.Square, .4), new(1319, .57, .12, Wave.Square, .4), new(1568, .69, .5, Wave.Square, .4)],
        [Signal.Warning] = [new(0, 0, .14, Wave.Noise, .45), new(440, .14, .16, Wave.Square, .45), new(330, .32, .3, Wave.Square, .45)],
        [Signal.Rest] = [new(784, 0, .16, Wave.Square, .28), new(587, .18, .16, Wave.Square, .28), new(494, .36, .45, Wave.Square, .26)], // three steps down: a rest between the rounds
        [Signal.Back] = [new(494, 0, .12, Wave.Square, .3), new(659, .14, .12, Wave.Square, .32), new(880, .28, .34, Wave.Square, .34)], // three steps up: the next round
        [Signal.Broken] = [new(620, 0, .95, Wave.Saw, .4, 70), new(0, .82, .5, Wave.Noise, .55)],
    };

    SoundPlayer? _playing;
    public double Volume { get; set; } = .6;

    public void Play(Signal signal)
    {
        if (Volume <= 0) return;
        try { _playing?.Stop(); _playing = new SoundPlayer(new MemoryStream(Render(signal, Volume * .55))); _playing.Play(); }
        catch (Exception e) when (e is InvalidOperationException or IOException) { } // no sound device: the warning is on the screen anyway
    }

    internal static byte[] Render(Signal signal, double volume)
    {
        var notes = Notes[signal];
        var mix = new double[(int)(Rate * (notes.Max(n => n.Start + n.Length) + .05))];
        var random = new Random(7);
        foreach (var n in notes)
        {
            double phase = 0, hold = 0;
            int first = (int)(n.Start * Rate), count = (int)(n.Length * Rate);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / Rate, f = n.To > 0 ? n.From * Math.Pow(n.To / n.From, t / n.Length) : n.From;
                phase = (phase + f / Rate) % 1;
                if (n.Wave == Wave.Noise && i % 7 == 0) hold = random.NextDouble() * 2 - 1;
                double v = n.Wave switch { Wave.Square => phase < .5 ? 1 : -1, Wave.Saw => phase * 2 - 1, _ => hold };
                double envelope = Math.Min(1, t / .008) * Math.Pow(.001 / n.Gain, t / n.Length) * n.Gain;
                mix[first + i] += v * envelope;
            }
        }
        var s = new MemoryStream();
        var w = new BinaryWriter(s);
        w.Write("RIFF"u8); w.Write(36 + mix.Length * 2); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(mix.Length * 2);
        foreach (var v in mix) w.Write((short)(Math.Clamp(v * volume, -1, 1) * short.MaxValue));
        return s.ToArray();
    }
}
