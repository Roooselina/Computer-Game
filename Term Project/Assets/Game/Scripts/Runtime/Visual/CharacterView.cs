using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 캐릭터의 보이는 부분. 로직은 Play("Walk") 같은 상태 이름과 Face(방향)만 호출한다.
    /// 피벗은 발바닥 중앙. 이 오브젝트(View)만 교체하면 그림이 바뀐다.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CharacterView : MonoBehaviour
    {
        public CharacterArt art;
        public SpriteRenderer sr;
        public Animator animator;
        string current;
        int facing = 1;
        Coroutine flashCo;
        Transform venelleWeapon;
        public Vector2 VenelleMuzzle
        {
            get
            {
                UpdateVenelleWeapon();
                return venelleWeapon != null && venelleWeapon.gameObject.activeSelf
                    ? (Vector2)venelleWeapon.TransformPoint(new Vector3(0.37f, 0.02f, 0f))
                    : (Vector2)transform.position + new Vector2(facing * 0.55f, 1f);
            }
        }

        void LateUpdate() => UpdateVenelleWeapon();

        void UpdateVenelleWeapon()
        {
            if (art == null || art.id != "venelle") return;
            var boss = GetComponentInParent<VenelleBoss>();
            bool armed = (boss != null && boss.Alive) || current == "Spray" || current == "Toss" || current == "Windup" || current == "Attack";
            if (venelleWeapon == null && armed && Game.I?.Config?.pixel != null)
            {
                venelleWeapon = new GameObject("AcidGauntlet").transform;
                venelleWeapon.SetParent(transform, false);
                var sprite = Resources.Load<Sprite>("EW/VenelleGauntlet");
                if (sprite != null)
                {
                    var renderer = new GameObject("WeaponSprite").AddComponent<SpriteRenderer>();
                    renderer.transform.SetParent(venelleWeapon, false);
                    renderer.transform.localRotation = Quaternion.Euler(0, 0, 90);
                    renderer.sprite = sprite;
                    renderer.sortingOrder = sr.sortingOrder + 1;
                }
                else
                {
                    WeaponPart("Casing", 0.06f, 0, 0.53f, 0.28f, new Color32(27, 26, 36, 255));
                    WeaponPart("Tank", 0.07f, 0.07f, 0.22f, 0.11f, new Color32(151, 253, 48, 255));
                    WeaponPart("Nozzle", 0.29f, 0.015f, 0.14f, 0.12f, new Color32(66, 73, 73, 255));
                }
            }
            if (venelleWeapon == null) return;
            venelleWeapon.gameObject.SetActive(armed && sr.enabled);
            venelleWeapon.localPosition = new Vector3(facing * 0.24f, current == "Spray" || current == "Attack" ? 0.91f : 0.75f, 0f);
            venelleWeapon.localScale = new Vector3(facing, 1f, 1f);
        }

        void WeaponPart(string part, float x, float y, float width, float height, Color color)
        {
            var node = new GameObject(part).transform;
            node.SetParent(venelleWeapon, false);
            var renderer = node.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Game.I.Config.pixel;
            renderer.color = color;
            renderer.sortingOrder = sr.sortingOrder + 1;
            node.localPosition = new Vector3(x, y, 0f);
            var size = renderer.sprite.bounds.size;
            node.localScale = new Vector3(width / size.x, height / size.y, 1f);
        }

        public static CharacterView Create(Transform parent, CharacterArt art, int sortingOrder = -1)
        {
            var go = new GameObject("View");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<CharacterView>();
            v.Setup(art, sortingOrder);
            return v;
        }

        public void Setup(CharacterArt a, int sortingOrder = -1)
        {
            art = a;
            sr = GetComponent<SpriteRenderer>();
            if (art == null) return;
            sr.sprite = art.defaultSprite;
            sr.sortingOrder = sortingOrder >= 0 ? sortingOrder : art.sortingOrder;
            transform.localPosition = new Vector3(0, art.hover, 0);
            RestoreVisualScale();
            if (art.controller != null)
            {
                animator = GetComponent<Animator>();
                if (animator == null) animator = gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = art.controller;
            }
            current = null;
            Play("Idle");
            Face(facing);
        }

        float sceneScale = 1f;

        public void SetSceneScale(float scale)
        {
            sceneScale = scale;
            RestoreVisualScale();
        }

        public void RestoreVisualScale()
        {
            float scale = (art != null ? art.visualScale : 1f) * sceneScale;
            transform.localScale = new Vector3(scale, scale, 1f);
        }

        public bool HasState(string state)
        {
            return animator != null && animator.runtimeAnimatorController != null && animator.HasState(0, Animator.StringToHash(state));
        }

        /// <summary>
        /// 2026-11-26 플레이 메모 A2: 가만히 서 있거나 앉아 있는 상태는 첫 프레임에 멈춘다 (팔다리가 움직이지 않는 idle).
        /// 예전 Idle 그림은 3프레임 숨쉬기라 서 있기만 해도 팔다리가 들썩였다.
        /// </summary>
        public static readonly HashSet<string> StillStates = new HashSet<string> { "Idle", "Sit", "SitQuiet", "LimpIdle" };
        public bool IsStill => current != null && StillStates.Contains(current);

        bool held;
        /// <summary>2026-11-27 플레이 메모 3차 5: 마지막 프레임에 멈춘 자세 (누운 채, 쓰러진 채). 다른 상태를 재생할 때까지 움직이지 않는다.</summary>
        public void PlayHeld(string state)
        {
            if (!HasState(state)) state = "Idle";
            current = state; held = true;
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.Play(state, 0, 0.999f);
            animator.speed = 0f;
        }

        public void Play(string state, bool restart = false)
        {
            if (!restart && current == state) return;
            held = false;
            current = state;
            if (HasRearClimb) SetSpriteFlip();
            if (animator == null || animator.runtimeAnimatorController == null) return;
            if (!HasState(state)) state = "Idle";
            animator.Play(state, 0, 0f);
            animator.speed = IsStill || StillStates.Contains(state) ? 0f : SceneWalk.Multiplier;   // 6차 2번: 연출 걷기 배율 (평소 1)
        }

        /// <summary>재생 속도. 멈춘 상태(StillStates)는 항상 0.</summary>
        public void SetSpeed(float s)
        {
            if (animator == null) return;
            animator.speed = IsStill || held ? 0f : s;
        }

        public string Current => current;

        public IEnumerator WaitForAnimation(string state)
        {
            if (!HasState(state)) yield break;
            int id = Animator.StringToHash(state);
            yield return null;
            while (this != null && animator != null && animator.isActiveAndEnabled && animator.speed > 0f)
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash != id || info.normalizedTime >= 1f) yield break;
                yield return null;
            }
        }

        public void Face(int dir)
        {
            if (dir == 0) return;
            facing = dir > 0 ? 1 : -1;
            if (art == null) { sr.flipX = facing < 0; return; }
            bool wantLeft = facing < 0;
            if (art.leftController != null && animator != null)
            {
                var target = wantLeft ? art.leftController : art.controller;
                if (animator.runtimeAnimatorController != target)
                {
                    animator.runtimeAnimatorController = target;
                    string s = current; current = null; Play(s ?? "Idle");
                }
                sr.flipX = false;
            }
            else
            {
                SetSpriteFlip();
            }
        }

        bool HasRearClimb => art != null && (art.id == "lu" || art.id == "venelle");

        void SetSpriteFlip()
        {
            sr.flipX = !(HasRearClimb && current == "Climb") &&
                art.flipForLeft && (art.facesRight ? facing < 0 : facing > 0);
        }

        public int Facing => facing;

        public void SetVisible(bool v) { if (sr != null) sr.enabled = v; }

        public void Flash(Color c, float time = 0.15f)
        {
            if (!isActiveAndEnabled) return;
            if (flashCo != null) StopCoroutine(flashCo);
            flashCo = StartCoroutine(FlashCo(c, time));
        }

        IEnumerator FlashCo(Color c, float t)
        {
            sr.color = c;
            yield return new WaitForSeconds(t);
            sr.color = Color.white;
            flashCo = null;
        }

        public float Height => art != null ? art.height * art.visualScale : 1.4f;
    }
}
