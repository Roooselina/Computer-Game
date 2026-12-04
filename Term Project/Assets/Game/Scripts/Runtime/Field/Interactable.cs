using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>조사 키(Z/E)로 상호작용할 수 있는 물건. 가까이 가면 'Z 조사' 표시가 뜬다.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();
        [Tooltip("저장·중복 방지에 쓰는 고정 ID")]
        public string id;
        public float range = 0.9f;
        public float rangeY = 0.8f;
        public string promptText = "조사";
        public Vector2 promptOffset = new Vector2(0, 1.3f);
        [Tooltip("2026-11-26 플레이 메모 B3: 조사(Space) 대신 쓰는 키. Interact 가 아니면 머리 위 안내에 키 이름을 함께 띄우고, Space(점프)를 먹지 않는다")]
        public Act key = Act.Interact;

        protected virtual void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        protected virtual void OnDisable() { All.Remove(this); }

        public virtual Vector3 PromptWorldPos => transform.position + (Vector3)promptOffset;
        public virtual string Prompt(Game g) => promptText;
        public virtual bool CanInteract(Game g) => true;
        public abstract IEnumerator Interact(Game g);
        public virtual void OnStateLoaded(GameState s) { }
    }
}
