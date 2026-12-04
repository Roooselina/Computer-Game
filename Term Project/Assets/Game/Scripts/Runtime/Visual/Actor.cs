using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>스토리 연출에서 이름으로 찾는 등장인물(플레이어·동료·NPC·보스).</summary>
    public class Actor : MonoBehaviour
    {
        public string actorId;
        public CharacterView view;
        static readonly List<Actor> all = new List<Actor>();

        void OnEnable() { if (!all.Contains(this)) all.Add(this); }
        void OnDisable() { all.Remove(this); }

        public static Actor Find(string id)
        {
            foreach (var a in all) if (a != null && a.actorId == id && a.isActiveAndEnabled) return a;
            return null;
        }

        /// <summary>id 그대로, 없으면 'id_' 로 시작하는 보이는 인물 (f -> f_hall, survivor -> survivor_tent 등).</summary>
        public static Actor FindLike(string id)
        {
            var a = Find(id);
            if (a != null) return a;
            // 2026-11-26 플레이 메모 B3: 같은 이름의 숨은 인물(예: kid008_hall)보다 지금 보이는 인물(kid008_meet)을 먼저 고른다
            foreach (var x in all) if (x != null && x.isActiveAndEnabled && x.actorId != null && x.actorId.StartsWith(id + "_") && x.view != null && x.view.sr != null && x.view.sr.enabled) return x;
            foreach (var x in all) if (x != null && x.isActiveAndEnabled && x.actorId != null && x.actorId.StartsWith(id + "_")) return x;
            return null;
        }

        public Vector3 HeadPos => transform.position + Vector3.up * ((view != null ? view.Height : 1.4f) + (view != null && view.art != null ? view.art.hover : 0) + 0.1f);
    }
}
