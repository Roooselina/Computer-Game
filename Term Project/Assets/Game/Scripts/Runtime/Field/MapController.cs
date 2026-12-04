using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace EW
{
    /// <summary>
    /// 맵마다 하나. 맵 ID·방 경계·낙하 복귀 높이를 갖고, 시작하면 Game 에 자신을 알린다.
    /// </summary>
    public class MapController : MonoBehaviour
    {
        public string mapId = "M00";
        public string title = "";
        public Rect bounds = new Rect(0, 0, 20, 12);
        [Tooltip("2026-11-27 5차 6번: 루의 발광을 낮은 밝기로 깜빡이게 (LuGlowSettings)")] public bool dimGlow;
        public float killMargin = 3f;
        public Color background = new Color(0.08f, 0.08f, 0.12f);
        [Header("소리")]
        public string ambience;
        public string music;
        [Tooltip("이 플래그가 있으면 환경음을 altAmbience 로 (예: 정전 이후)")] public string altAmbienceFlag;
        public string altAmbience;
        [Tooltip("연출 전용 장소: HUD 를 숨긴다")] public bool hideHud;
        [Tooltip("시설 경보가 켜지면 경보 환경음·반복 방송을 쓰는 장소")] public bool useAlarmAmbience;
        [Tooltip("컴퓨터·포획 단말 안: WASD 무중력 이동")] public bool zeroG;
        [Tooltip("2026-11-26: 다친 몸으로 절뚝이며 걷는 장소 (걷기 그림 Limp, 조금 느리게)")] public bool limp;
        [Tooltip("2026-11-27: 어두운 장면 (루만 빛난다). 꺼져 있으면 어둠 막이 있어도 루는 빛나지 않는다")] public bool darkScene;
        [Tooltip("2026-11-26: 회상 장면에서 루와 라비엘 그림 크기 (회상 속 아이들과 맞춘다). 0 이면 그대로")] public float heroScale;
        [Tooltip("동료를 따라오게 하지 않는 장면 맵 (단말 안 등)")] public bool noCompanion;
        [Tooltip("포획 단말 안: 큰 방전 봉인 (GDD 3.3)")] public bool sealSkills;
        public enum CameraFramingOverride { Auto, LowerQuarter, Classic }
        [Tooltip("2026-11-26 카메라 구도 예외. Auto: 오프닝(P..)과 무중력 맵은 예전 구도, 나머지는 루 몸 가운데가 화면 아래 1/4 (CameraFramingSettings)")]
        public CameraFramingOverride cameraFraming;
        [Range(0.1f, 0.75f)] public float introFeetAt = 0.3111111f;
        public float KillY => bounds.yMin - killMargin;

        readonly List<SpawnPoint> spawns = new List<SpawnPoint>();
        readonly List<Vector2[]> junkyardHeaps = new List<Vector2[]>();

        void Awake()
        {
            GetComponentsInChildren(true, spawns);
            switch (mapId)
            {
                case "M20": AddHeap(18f, 28f, 0.72f); break;
                case "M21": AddHeap(5f, 15f, 0.52f); AddHeap(31f, 40f, 0.58f); break;
                case "M22": AddHeap(12f, 16.5f, 0.42f); AddHeap(28.7f, 33f, 0.42f); break;
                case "M49": AddHeap(17f, 24f, 0.62f); AddHeap(33f, 40f, 0.56f); break;
                case "M50": AddHeap(6f, 12f, 0.48f); break;
            }
        }

        void AddHeap(float left, float right, float height)
        {
            var heap = new[] { new Vector2(left, 5f), new Vector2(Mathf.Lerp(left, right, 0.4f), 5f + height),
                new Vector2(Mathf.Lerp(left, right, 0.6f), 5f + height), new Vector2(right, 5f) };
            junkyardHeaps.Add(heap);
            var surface = new GameObject("JunkyardHeapSurface");
            surface.transform.SetParent(transform, false);
            var polygon = surface.AddComponent<PolygonCollider2D>();
            var path = new List<Vector2>(heap) { new Vector2(right, 4.8f), new Vector2(left, 4.8f) };
            polygon.SetPath(0, path);
        }

        public bool TryGetJunkyardHeapHeight(float worldX, out float worldY)
        {
            worldY = 0f;
            float x = worldX - transform.position.x;
            foreach (var heap in junkyardHeaps)
            {
                if (x < heap[0].x || x > heap[heap.Length - 1].x) continue;
                for (int i = 1; i < heap.Length; i++)
                {
                    var to = heap[i];
                    if (x > to.x) continue;
                    var from = heap[i - 1];
                    worldY = transform.position.y + Mathf.Lerp(from.y, to.y, Mathf.InverseLerp(from.x, to.x, x));
                    return true;
                }
            }
            return false;
        }

        void Start()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                PixelScreen.Ensure().Attach(cam);
                if (CameraRig.ModeFor(this) == CameraRig.Framing.LowerQuarter)
                {
                    // 카메라 세로 경계를 풀었으니 방 바깥은 검게: 배경은 검정, 방 안은 원래 배경색 판, 천장 위와 바닥 아래에 검은 가림막
                    cam.backgroundColor = Color.black;
                    BuildOutsideMask();
                }
                else cam.backgroundColor = background;
            }
            var g = Game.Ensure();
            if (g != null && g.Map != this) g.OnMapReady(this);
        }

        /// <summary>방 안 배경색 판 (맨 뒤)과 방 위아래 검은 가림막 (맨 앞). 가로로는 카메라가 방 안에 묶여 있어 필요 없다.</summary>
        void BuildOutsideMask()
        {
            if (transform.Find("OutsideMask") != null) return;
            var tex = Texture2D.whiteTexture;
            var px = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            var root = new GameObject("OutsideMask").transform;
            root.SetParent(transform, false);
            float wide = bounds.width + 80f, tall = 40f;
            void Quad(string n, Vector2 c, Vector2 size, Color col, int order)
            {
                var go = new GameObject(n); go.transform.SetParent(root, false);
                go.transform.position = new Vector3(c.x, c.y, 0);
                go.transform.localScale = new Vector3(size.x, size.y, 1);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = px; sr.color = col; sr.sortingOrder = order;
            }
            Quad("RoomBackdrop", bounds.center, bounds.size, background, -30000);
            Quad("MaskTop", new Vector2(bounds.center.x, bounds.yMax + tall / 2f), new Vector2(wide, tall), Color.black, 500);
            Quad("MaskBottom", new Vector2(bounds.center.x, bounds.yMin - tall / 2f), new Vector2(wide, tall), Color.black, 500);
        }

        public SpawnPoint GetSpawn(string id)
        {
            if (spawns.Count == 0) GetComponentsInChildren(true, spawns);
            foreach (var s in FindSpawnsInScene()) if (s.id == id) return s;
            return null;
        }

        /// <summary>시작 위치는 MapController 아래에 둔다 (구성 도구가 그렇게 만든다).</summary>
        List<SpawnPoint> FindSpawnsInScene()
        {
            GetComponentsInChildren(true, spawns);
            return spawns;
        }

        public Vector2 DefaultSpawn()
        {
            var s = GetSpawn("start");
            if (s != null) return s.transform.position;
            var all = FindSpawnsInScene();
            return all.Count > 0 ? (Vector2)all[0].transform.position : bounds.center;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(bounds.center, bounds.size);
        }
    }
}
