using System;
using System.IO;

// Every sound is made here from arithmetic. Short and quiet.
public static class Sounds {
    const int Rate = 22050;
    static byte[] Wav(double[] mix, double gain) {
        MemoryStream s = new MemoryStream(); BinaryWriter w = new BinaryWriter(s); int n = mix.Length;
        w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(n * 2);
        for (int i = 0; i < n; i++) w.Write((short)(Math.Tanh(mix[i]) * gain));
        w.Flush(); return s.ToArray();
    }
    // Doris's rubber stamp: a short wooden thunk with a papery slap.
    public static byte[] Stamp() {
        int n = (int)(0.22 * Rate); double[] m = new double[n]; Random r = new Random(8);
        for (int i = 0; i < n; i++) {
            double t = i / (double)Rate;
            m[i] = Math.Sin(2 * Math.PI * (140 + 90 * Math.Exp(-t * 60)) * t) * Math.Exp(-t * 30) * 1.1 + (r.NextDouble() * 2 - 1) * 0.5 * Math.Exp(-t * 120);
        }
        return Wav(m, 9000);
    }
    // Two soft notes going down: the lights are about to go out.
    public static byte[] Lights() {
        int n = (int)(0.9 * Rate); double[] m = new double[n];
        for (int i = 0; i < n; i++) {
            double t = i / (double)Rate, f = t < 0.4 ? 784 : 523, tt = t < 0.4 ? t : t - 0.4;
            m[i] = Math.Sin(2 * Math.PI * f * t) * Math.Exp(-tt * 6) * 0.6;
        }
        return Wav(m, 6000);
    }
}
