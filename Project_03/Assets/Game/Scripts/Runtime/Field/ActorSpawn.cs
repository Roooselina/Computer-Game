using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>스토리용 등장인물 배치 표시 (베넬·연구원 등). 시작하면 그래픽을 붙인다.</summary>
    public class ActorSpawn : MonoBehaviour
    {
        public string actorId;
        public string artId;
        public int facing = -1;
        public string requireFlag;
        public string hideFlag;
        public string hideFlag2;
        public string idleState = "Idle";
        [Tooltip("2026-11-27 5차 6번: 그림을 90도 눕혀 바닥에 가로로 눕힌다 (원본 그림은 그대로, 회전만)")] public bool lying;
        [Tooltip("눕힐 때 쓰는 그림의 보이는 부분 (피벗 기준 유닛: xMin, yMin, xMax, yMax). 씬 만들 때 원본 PNG 의 불투명 영역으로 정한다")] public Vector4 opaqueRect;
        [Tooltip("이 플래그가 있으면 쓰러진 상태로 downPos 에 둔다 (불러오기 후 복원)")] public string downFlag;
        public string downState = "Down";
        [Tooltip("2026-11-28 6차 4번: 이 플래그가 켜지기 전에는 맵을 불러온 첫 프레임부터 그림을 끈다 (등장 연출이 시작될 때 Reveal 로 보인다). 인물은 찾을 수 있게 남긴다")] public string hiddenUntilFlag;
        public Vector3 downPos;
        Actor actor;
        bool wasDown;
        [System.NonSerialized] public bool HideForCutscene;
        /// <summary>2026-11-27 4차 4번: 걸어서 퇴장한 인물 (이 맵에 있는 동안 숨김). StoryEvents.ShowActor(id, true) 가 지운다.</summary>
        [System.NonSerialized] public bool exited;

        void Start()
        {
            var g = Game.I;
            if (g == null) return;
            actor = gameObject.AddComponent<Actor>();
            actor.actorId = actorId;
            actor.view = CharacterView.Create(transform, g.Config.GetArt(string.IsNullOrEmpty(artId) ? actorId : artId), 9);
            actor.view.Face(facing);
            actor.view.Play(idleState);
            if (!string.IsNullOrEmpty(hiddenUntilFlag) && g.State != null && !g.State.Has(hiddenUntilFlag)) HideForCutscene = true;
            if (lying) LieDown();
            if (!string.IsNullOrEmpty(downFlag) && g.State != null && g.State.Has(downFlag))
            {
                transform.position = downPos; actor.view.Play(downState); wasDown = true;
            }
            Refresh();
        }

        void Update() { Refresh(); }

        /// <summary>쓰러진 상태를 즉시 적용 (컷신을 건너뛸 때 등장 전이었던 인물도 정리).</summary>
        public void ApplyDown()
        {
            if (string.IsNullOrEmpty(downFlag)) return;
            transform.position = downPos;
            wasDown = true;
            if (actor != null && actor.view != null) actor.view.Play(downState);
        }

        public static void ApplyDownAll()
        {
            foreach (var a in Object.FindObjectsByType<ActorSpawn>())
                if (!string.IsNullOrEmpty(a.downFlag) && Game.I != null && Game.I.State != null && Game.I.State.Has(a.downFlag)) a.ApplyDown();
        }

        public void ForceRefresh() { Refresh(); }

        /// <summary>6차 4번: 등장 연출이 시작될 때 그림을 켠다 (hiddenUntilFlag 로 숨겨 둔 인물).</summary>
        public static void Reveal(string id)
        {
            foreach (var a in Object.FindObjectsByType<ActorSpawn>(FindObjectsInactive.Include)) if (a.actorId == id) { a.HideForCutscene = false; a.Refresh(); }
        }

        /// <summary>
        /// 그림을 눕힌다: 머리가 바라보는 쪽(facing)으로 90도 돌리고, 보이는 부분의 가장 낮은 점이 바닥(스폰 높이)에 닿게 올린다.
        /// 누운 몸의 두께(세로) = 보이는 부분의 가로 폭.
        /// </summary>
        public void LieDown()
        {
            if (actor == null || actor.view == null) return;
            var v = actor.view.transform;
            float rot = facing < 0 ? 90f : -90f;   // 왼쪽을 보면 머리가 왼쪽으로 가게 눕는다
            v.localRotation = Quaternion.Euler(0, 0, rot);
            bool flip = actor.view.sr != null && actor.view.sr.flipX;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var c in new[] { new Vector2(opaqueRect.x, opaqueRect.y), new Vector2(opaqueRect.z, opaqueRect.y), new Vector2(opaqueRect.x, opaqueRect.w), new Vector2(opaqueRect.z, opaqueRect.w) })
            {
                var q = new Vector2((flip ? -c.x : c.x) * v.localScale.x, c.y * v.localScale.y);
                var r = (Vector2)(Quaternion.Euler(0, 0, rot) * q);
                minY = Mathf.Min(minY, r.y); maxY = Mathf.Max(maxY, r.y);
            }
            v.localPosition = new Vector3(0, -minY, 0);
            LyingThickness = maxY - minY;
        }
        /// <summary>누운 몸의 두께 (보이는 부분, 유닛). 테스트와 보고용.</summary>
        [System.NonSerialized] public float LyingThickness;

        void Refresh()
        {
            var g = Game.I;
            if (g == null || g.State == null || actor == null) return;
            bool show = (string.IsNullOrEmpty(requireFlag) || g.State.Has(requireFlag)) && (string.IsNullOrEmpty(hideFlag) || !g.State.Has(hideFlag))
                        && (string.IsNullOrEmpty(hideFlag2) || !g.State.Has(hideFlag2));
            if (exited) show = false;
            if (actor.view != null)
            {
                if (exited && actor.view.gameObject.activeSelf) actor.view.gameObject.SetActive(false);
                else if (!exited && !actor.view.gameObject.activeSelf) actor.view.gameObject.SetActive(true);
                actor.view.SetVisible(show && !HideForCutscene);
            }
            actor.enabled = show;
            if (!wasDown && !string.IsNullOrEmpty(downFlag) && g.State.Has(downFlag)) { wasDown = true; if (actor.view != null) actor.view.Play(downState); }
        }
    }
}
