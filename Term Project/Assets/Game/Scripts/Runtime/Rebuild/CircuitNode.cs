using System.Collections;
using UnityEngine;

namespace EW
{
    /// <summary>누를 수 있는 회로 노드 (작은 사각 점 + 표식 글자). 루가 가까이 오면 커지고 밝아진다 (강조). 상호작용 키로 누른다.</summary>
    public class CircuitNode : Interactable
    {
        public string label;
        public bool correct;
        CircuitEscape owner;
        SpriteRenderer dot, ring; TextMesh text;
        float flashT; Color flashC;
        public bool Highlighted { get; private set; }
        static Font font;

        public static CircuitNode Create(CircuitEscape owner, string label, Vector2 pos, bool correct, Sprite px)
        {
            var go = new GameObject("CircuitNode_" + label.Replace(' ', '_'));
            go.transform.SetParent(owner.transform, false); go.transform.position = pos;
            var n = go.AddComponent<CircuitNode>();
            n.owner = owner; n.label = label; n.correct = correct; n.id = "circuit_" + label;
            n.promptText = "회로 누르기"; n.range = 0.9f; n.rangeY = 0.9f; n.promptOffset = new Vector2(0, 0.9f);
            float s = px != null ? px.bounds.size.x : 0.125f;
            var r = new GameObject("Ring"); r.transform.SetParent(go.transform, false);
            n.ring = r.AddComponent<SpriteRenderer>(); n.ring.sprite = px; n.ring.sortingOrder = -6; n.ring.color = new Color(0.3f, 0.55f, 0.7f, 0.8f);
            r.transform.localScale = new Vector3(0.62f / s, 0.62f / s, 1);
            var d = new GameObject("Dot"); d.transform.SetParent(go.transform, false);
            n.dot = d.AddComponent<SpriteRenderer>(); n.dot.sprite = px; n.dot.sortingOrder = -5; n.dot.color = new Color(0.55f, 0.85f, 1f);
            d.transform.localScale = new Vector3(0.36f / s, 0.36f / s, 1);
            var t = new GameObject("Label"); t.transform.SetParent(go.transform, false); t.transform.localPosition = new Vector3(0, -0.55f, 0);
            n.text = t.AddComponent<TextMesh>();
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            n.text.font = font; n.text.text = label; n.text.fontSize = 48; n.text.characterSize = 0.058f; n.text.anchor = TextAnchor.UpperCenter; n.text.color = new Color(0.7f, 0.85f, 0.95f, 0.85f);
            var mr = t.GetComponent<MeshRenderer>(); if (font != null) mr.sharedMaterial = font.material; mr.sortingOrder = -4;
            return n;
        }

        public override bool CanInteract(Game g) => owner != null && !owner.Solved && !owner.Locked;
        public override IEnumerator Interact(Game g) { if (owner != null) yield return owner.Press(g, this); }

        public void Flash(Color c) { flashT = 0.35f; flashC = c; }

        void Update()
        {
            var g = Game.I;
            // 강조 = 지금 상호작용 키가 누를 대상 (루가 가까이 와서 이 노드가 선택됨)
            Highlighted = g != null && g.Player != null && g.Player.Focus == this && owner != null && !owner.Solved;
            float z = Highlighted ? 1.45f : 1f;
            transform.localScale = Vector3.one * Mathf.MoveTowards(transform.localScale.x, z, 6f * Time.deltaTime);
            Color baseC = Highlighted ? new Color(1f, 0.95f, 0.55f) : new Color(0.55f, 0.85f, 1f);
            if (flashT > 0) { flashT -= Time.deltaTime; baseC = flashC; }
            if (dot != null) dot.color = baseC;
            if (ring != null) ring.color = Highlighted ? new Color(1f, 0.85f, 0.4f, 0.9f) : new Color(0.3f, 0.55f, 0.7f, 0.8f);
            if (text != null) text.color = Highlighted ? Color.white : new Color(0.7f, 0.85f, 0.95f, 0.85f);
        }
    }
}
