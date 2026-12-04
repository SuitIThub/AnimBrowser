using System.Collections.Generic;
using System.Globalization;
using System.Text;
using HS2SandboxPlugin.AnimBrowserNext.Model.Catalog;

namespace HS2SandboxPlugin.AnimBrowserNext.Model.History
{
    /// <summary>What one character is doing (spec §7.4): animation, speed, position in the cycle, pause, forced loop,
    /// FK/IK. <see cref="Anim"/> null = no animation (stopped).</summary>
    public sealed class AnimState
    {
        public AnimRef? Anim;
        public float Speed = 1f;
        /// <summary>Normalized time in the clip (0..1).</summary>
        public float Time;
        public bool Paused;
        public bool ForceLoop;
        public bool Fk;
        public bool Ik;
        /// <summary>The card this state was applied from, if any (the history shows its name).</summary>
        public string? CardId;

        public AnimState Clone() => (AnimState)MemberwiseClone();

        public bool SameAs(AnimState o) =>
            Anim == o.Anim && Speed == o.Speed && Time == o.Time && Paused == o.Paused && ForceLoop == o.ForceLoop
            && Fk == o.Fk && Ik == o.Ik && CardId == o.CardId;

        /// <summary>Same except speed and time (those changes are merged while the user drags a slider).</summary>
        public bool SameExceptSpeedTime(AnimState o) =>
            Anim == o.Anim && Paused == o.Paused && ForceLoop == o.ForceLoop && Fk == o.Fk && Ik == o.Ik && CardId == o.CardId;

        internal void Write(StringBuilder sb)
        {
            sb.Append("{\"anim\": ").Append(Anim.HasValue ? MiniJson.Quote(Anim.Value.Key) : "null")
              .Append(", \"speed\": ").Append(MiniJson.Num(Speed))
              .Append(", \"time\": ").Append(MiniJson.Num(Time))
              .Append(", \"paused\": ").Append(Paused ? "true" : "false")
              .Append(", \"loop\": ").Append(ForceLoop ? "true" : "false")
              .Append(", \"fk\": ").Append(Fk ? "true" : "false")
              .Append(", \"ik\": ").Append(Ik ? "true" : "false")
              .Append(", \"card\": ").Append(CardId == null ? "null" : MiniJson.Quote(CardId)).Append('}');
        }

        internal static AnimState Read(Dictionary<string, object?>? o)
        {
            var s = new AnimState();
            if (o == null) return s;
            if (AnimRef.TryParse(MiniJson.GetString(o, "anim"), out var r)) s.Anim = r;
            s.Speed = (float)MiniJson.GetNum(o, "speed", 1);
            s.Time = (float)MiniJson.GetNum(o, "time");
            s.Paused = MiniJson.GetBool(o, "paused");
            s.ForceLoop = MiniJson.GetBool(o, "loop");
            s.Fk = MiniJson.GetBool(o, "fk");
            s.Ik = MiniJson.GetBool(o, "ik");
            s.CardId = MiniJson.GetString(o, "card");
            return s;
        }
    }
}
