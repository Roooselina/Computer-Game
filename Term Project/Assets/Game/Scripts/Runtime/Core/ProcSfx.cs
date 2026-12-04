using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 2026-11-27 플레이 메모 3차: 소리 에셋이 없는 효과음은 글자로 때우지 않고 코드로 만든 임시 소리 (AudioClip.Create) 를 쓴다.
    /// 이름이 sfx_gen_ 으로 시작하면 AudioManager.Get 이 처음 쓸 때 여기서 만든다.
    /// </summary>
    public static class ProcSfx
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> made = new Dictionary<string, AudioClip>();
        public static readonly string[] Names = { "sfx_gen_whirr", "sfx_gen_flicker", "sfx_gen_knock", "sfx_gen_grab", "sfx_gen_gasp", "sfx_gen_howl", "sfx_gen_crackle" };

        public static AudioClip Get(string name)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith("sfx_gen_")) return null;
            if (made.TryGetValue(name, out var c) && c != null) return c;
            float[] d = null;
            switch (name)
            {
                case "sfx_gen_whirr": d = Whirr(); break;
                case "sfx_gen_flicker": d = Flicker(); break;
                case "sfx_gen_knock": d = Knock(); break;
                case "sfx_gen_grab": d = Grab(); break;
                case "sfx_gen_gasp": d = Gasp(); break;
                case "sfx_gen_howl": d = Howl(); break;
                case "sfx_gen_crackle": d = Crackle(); break;
            }
            if (d == null) return null;
            c = AudioClip.Create(name, d.Length, 1, Rate, false);
            c.SetData(d, 0);
            made[name] = c;
            return c;
        }

        /// <summary>2026-11-27 5차 2-3: 괴물 울부짖음. 낮게 떨리는 톱니파가 올라갔다 내려오고 거친 숨소리가 섞인다 (1.1초).</summary>
        static float[] Howl()
        {
            int n = (int)(Rate * 1.1f); var d = new float[n];
            var rnd = new System.Random(19); double ph = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, k = t / 1.1f;
                float f = Mathf.Lerp(95f, 160f, Mathf.Sin(k * Mathf.PI)) * (1f + 0.06f * Mathf.Sin(2 * Mathf.PI * 11f * t));
                ph += 2 * Mathf.PI * f / Rate;
                float saw = (float)(ph / (2 * Mathf.PI) % 1.0) * 2f - 1f;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((1.1f - t) / 0.35f);
                d[i] = (saw * 0.5f + Mathf.Sin((float)ph * 0.5f) * 0.3f + (float)(rnd.NextDouble() * 2 - 1) * 0.22f) * env * 0.6f;
            }
            return d;
        }

        /// <summary>2026-11-27 5차 2-3, 4: 바닥을 따라 퍼지는 전기 찌지직 소리. 짧은 딱딱 소리가 빠르게 이어진다 (0.6초).</summary>
        static float[] Crackle()
        {
            int n = (int)(Rate * 0.6f); var d = new float[n]; var rnd = new System.Random(23);
            float burst = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                if (rnd.NextDouble() < 0.004) burst = 1f;
                burst *= 0.993f;
                float hum = Mathf.Sin(2 * Mathf.PI * 60f * t) * 0.15f;
                d[i] = ((float)(rnd.NextDouble() * 2 - 1) * (0.15f + burst * 0.8f) + hum) * Mathf.Clamp01((0.6f - t) / 0.15f) * 0.7f;
            }
            return d;
        }

        /// <summary>위이잉: 낮은 소리에서 높아지는 발전 소리 (1.3초).</summary>
        static float[] Whirr()
        {
            int n = (int)(Rate * 1.3f); var d = new float[n];
            var rnd = new System.Random(7); double ph = 0, ph2 = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, k = t / 1.3f;
                float f = Mathf.Lerp(80f, 430f, Mathf.SmoothStep(0, 1, k));
                ph += 2 * Mathf.PI * f / Rate; ph2 += 2 * Mathf.PI * f * 2.01f / Rate;
                float env = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((1.3f - t) / 0.25f);
                float buzz = Mathf.Sign(Mathf.Sin((float)ph)) * 0.25f + Mathf.Sin((float)ph2) * 0.2f + Mathf.Sin((float)ph) * 0.35f;
                d[i] = (buzz + (float)(rnd.NextDouble() * 2 - 1) * 0.04f) * env * 0.5f;
            }
            return d;
        }

        /// <summary>형광등이 깜빡이는 짧은 지직 소리 (0.09초).</summary>
        static float[] Flicker()
        {
            int n = (int)(Rate * 0.09f); var d = new float[n]; var rnd = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float hum = Mathf.Sin(2 * Mathf.PI * 120f * t) * 0.4f;
                d[i] = (hum + (float)(rnd.NextDouble() * 2 - 1) * 0.35f) * Mathf.Exp(-t * 30f) * 0.6f;
            }
            return d;
        }

        /// <summary>문을 주먹으로 쾅 두드리는 낮은 소리 (0.18초).</summary>
        static float[] Knock()
        {
            int n = (int)(Rate * 0.18f); var d = new float[n]; var rnd = new System.Random(11);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float body = Mathf.Sin(2 * Mathf.PI * Mathf.Lerp(150f, 70f, t / 0.18f) * t);
                d[i] = (body * 0.8f + (float)(rnd.NextDouble() * 2 - 1) * 0.3f * Mathf.Exp(-t * 80f)) * Mathf.Exp(-t * 22f) * 0.8f;
            }
            return d;
        }

        /// <summary>옷깃을 확 움켜쥐는 소리 (0.16초).</summary>
        static float[] Grab()
        {
            int n = (int)(Rate * 0.16f); var d = new float[n]; var rnd = new System.Random(5); float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.35f);
                d[i] = lp * Mathf.Clamp01(t / 0.01f) * Mathf.Exp(-t * 18f) * 0.9f;
            }
            return d;
        }

        /// <summary>헉 하고 숨을 들이켜는 짧은 소리 (0.22초).</summary>
        static float[] Gasp()
        {
            int n = (int)(Rate * 0.22f); var d = new float[n]; var rnd = new System.Random(9); float lp = 0;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.12f);
                float env = Mathf.Clamp01(t / 0.05f) * Mathf.Clamp01((0.22f - t) / 0.08f);
                d[i] = lp * env * 1.4f;
            }
            return d;
        }
    }
}
