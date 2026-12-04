using UnityEngine;

namespace EW
{
    /// <summary>Displays Venelle walking with Lu while the saved support state is active.</summary>
    public class CarriedFollow : MonoBehaviour
    {
        public const float FrameRate = 5f;
        public const float PairOffset = 0.28f;

        PlayerController player;
        CharacterView venelle;
        SpriteRenderer pair, luSprite, venelleSprite;
        Sprite[] frames;
        float stride;
        bool luHidden, venelleHidden, usingPair;

        internal static Sprite[] LoadFrames()
        {
            var frames = new Sprite[4];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = Resources.Load<Sprite>("EW/Vfx/SupportedWalk/Step" + (i + 1));
                if (frames[i] == null) return null;
            }
            return frames;
        }

        public void Init(PlayerController controller, CharacterView view)
        {
            player = controller;
            venelle = view;
            luSprite = player.View?.sr;
            venelleSprite = venelle.sr;
            frames = LoadFrames();
            if (frames == null || luSprite == null || venelleSprite == null) return;

            var visual = new GameObject("SupportedWalk");
            visual.transform.SetParent(transform, false);
            pair = visual.AddComponent<SpriteRenderer>();
            pair.sortingLayerID = luSprite.sortingLayerID;
            pair.sortingOrder = Mathf.Max(luSprite.sortingOrder, venelleSprite.sortingOrder);
            pair.sprite = frames[0];
            pair.enabled = false;
        }

        void LateUpdate()
        {
            if (player == null || venelle == null || !player.Carrying)
            {
                ShowPair(false);
                return;
            }

            bool moving = Mathf.Abs(player.Velocity.x) > 0.05f;
            if (pair != null)
            {
                ShowPair(true);
                pair.enabled = luSprite != null && luSprite.enabled && venelleSprite != null && venelleSprite.enabled;
                if (luSprite != null) pair.color = luSprite.color;
                transform.localPosition = Vector3.left * (player.Facing * PairOffset);
                pair.flipX = player.Facing < 0;
                if (moving) stride = Mathf.Repeat(stride + Time.deltaTime * FrameRate, frames.Length);
                pair.sprite = frames[(int)stride];
                return;
            }

            transform.localPosition = Vector3.left * (player.Facing * 0.42f);
            venelle.Face(player.Facing);
            venelle.sr.sortingOrder = 11;
            venelle.Play("Supported");
            venelle.SetSpeed(moving ? 1f : 0f);
        }

        void ShowPair(bool on)
        {
            if (pair == null || usingPair == on) return;
            usingPair = on;
            pair.enabled = on;
            if (on)
            {
                luHidden = luSprite != null && luSprite.forceRenderingOff;
                venelleHidden = venelleSprite != null && venelleSprite.forceRenderingOff;
            }
            if (luSprite != null) luSprite.forceRenderingOff = on || luHidden;
            if (venelleSprite != null) venelleSprite.forceRenderingOff = on || venelleHidden;
        }

        void OnDisable() => ShowPair(false);
    }
}
