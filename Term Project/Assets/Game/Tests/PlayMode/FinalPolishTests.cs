using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace EW.Tests
{
    /// <summary>
    /// 2026-11-30 최종 정리의 PlayMode 시험. 자동 시험이며 사람 플레이가 아니다.
    /// 결과 줄은 Temp/EWBridge/fp_report.txt 에 남긴다.
    /// </summary>
    public class FinalPolishTests
    {
        string dir;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "ew_fp_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            SaveSystem.OverrideDirectory = dir;
            GameInput.AutoAdvance = true; GameInput.AutoReadDelay = 0;
            GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            GameInput.ClearContexts();
            MenuList.ScriptedChoices.Clear();
            TimeCtl.ClearAll();
            Hazard.ForcePause = false;
        }

        [TearDown]
        public void TearDown()
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            if (PixelScreen.I != null) UnityEngine.Object.DestroyImmediate(PixelScreen.I.gameObject);
            if (AudioManager.I != null) UnityEngine.Object.DestroyImmediate(AudioManager.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ResetTestHooks();
            GameInput.ClearContexts();
            Hazard.ForcePause = false;
            Game.SkipMapEnterEvents = false;
            SceneWalk.Reset();
            SaveSystem.OverrideDirectory = null;
            try { Directory.Delete(dir, true); } catch { }
        }

        static Game G => Game.I;
        static IEnumerator Until(Func<bool> c, float t, string what) => Stage3Tests.Until(c, t, what);
        static IEnumerator Secs(float s) => Stage3Tests.Secs(s);

        internal static void Report(string line)
        {
            Debug.Log("[EW] " + line);
            try { Directory.CreateDirectory("Temp/EWBridge"); File.AppendAllText("Temp/EWBridge/fp_report.txt", DateTime.Now.ToString("HH:mm:ss") + " " + line + Environment.NewLine); } catch { }
        }

        internal static IEnumerator Boot(string presetId, Action<GameState> extra = null)
        {
            if (Game.I != null) UnityEngine.Object.DestroyImmediate(Game.I.gameObject);
            ReviewMode.OnReturnToTitle();
            GameInput.ClearContexts(); GameInput.Virtual.ReleaseAll(); GameInput.Virtual.Skip = false;
            SceneManager.LoadScene("Title");
            yield return Until(() => Game.I != null, 10, "Game 생성");
            yield return null;
            var e = WorldLayout.I.Events.First(x => x.id == presetId);
            var opts = ReviewMode.VenelleOptions(e);
            var d = ReviewMode.BuildPreset(SaveData.NewGame(), e, opts.Count > 0 ? opts[0] : "keep", out _);
            G.State = new GameState(d, G.Db);
            extra?.Invoke(G.State);
            G.GoToMap(e.map, string.IsNullOrEmpty(e.spawn) ? "start" : e.spawn);
            if (!string.IsNullOrEmpty(e.run)) G.StartCoroutine(ReviewMode.RunAfter(G, e.map, e.run));
            yield return Until(() => G.CurrentMapId == e.map && !G.Loading, 40, "프리셋 " + presetId);
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator FP_NewGameMenu_DoesNotLoadSavedCompanion()
        {
            var saved = SaveData.NewGame();
            saved.mapId = "M16";
            saved.venelleState = "ally";
            saved.flags.Add("venelle_choco");
            Assert.That(SaveSystem.Write(saved, out var error), Is.True, error);
            GameInput.AutoAdvance = false;
            SceneManager.LoadScene("Title");
            yield return Until(() => GameObject.Find("TitleCanvas") != null, 10, "title menu");
            Assert.That(Camera.main.targetTexture, Is.Not.Null);
            var listener = AudioManager.I.GetComponentInChildren<AudioListener>();
            Assert.That(listener.isActiveAndEnabled, Is.True);
            Assert.That(UnityEngine.Object.FindObjectsByType<AudioListener>().Count(a => a.isActiveAndEnabled), Is.EqualTo(1));
            GameInput.Virtual.Tap(Act.Interact);
            yield return Until(() => Game.ChoiceOpen, 5, "new-game confirmation");
            yield return Secs(0.45f);
            GameInput.Virtual.Tap(Act.Interact);
            yield return Until(() => G.CurrentMapId == "P01" && !G.Loading, 15, "opening scene");
            Assert.That(G.State.D.venelleState, Is.EqualTo("pending"));
            Assert.That(G.State.Has("venelle_choco"), Is.False);
            Assert.That(G.Companion, Is.Null);
            Assert.That(Camera.main.targetTexture, Is.Not.Null);
            Assert.That(AudioManager.I.GetComponentInChildren<AudioListener>(), Is.SameAs(listener));
            Assert.That(UnityEngine.Object.FindObjectsByType<AudioListener>().Count(a => a.isActiveAndEnabled), Is.EqualTo(1));
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator FP_TitleMusic_OnlyNewGameStartsIntro()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => GameObject.Find("TitleCanvas") != null, 10, "title");
            yield return Secs(1.2f);
            Assert.That(SoundDirector.I.PlayingChannels(), Is.Empty);
            Assert.That(AudioManager.I.CurrentMusic, Is.Null);

            GameInput.Virtual.Tap(Act.Interact);
            yield return Until(() => G.CurrentMapId == "P01" && !G.Loading, 12, "new game");
            Assert.That(SoundDirector.I.ChannelSound("bgm"), Is.EqualTo("bgm_intro"));

            G.ReturnToTitle();
            yield return Until(() => GameObject.Find("TitleCanvas") != null && G.State == null, 10, "back to title");
            yield return Secs(0.1f);
            Assert.That(SoundDirector.I.PlayingChannels(), Is.Empty);
            var saved = SaveData.NewGame();
            saved.mapId = "M20";
            saved.flags.Add("f_light_on");
            Assert.That(SaveSystem.Write(saved, out var error), Is.True, error);
            Assert.That(G.ContinueGame(out error), Is.True, error);
            yield return Until(() => G.CurrentMapId == "M20" && !G.Loading && SoundDirector.I.ChannelSound("bgm") != null, 12, "continue music");
            Assert.That(SoundDirector.I.ChannelSound("bgm"), Is.EqualTo("bgm_junkyard"));
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator LabWakeDialogueUsesTheLowPainSprite()
        {
            yield return Boot("ch1_lab", state => state.Set("op_tank_done", false));
            yield return Until(() => SoundDirector.LastLine == "n_b_wake#0" && G.UI.dialogue.Open,
                80f, "first lab wake line");
            Assert.That(G.Player.AnimOverride, Is.EqualTo("PainCrouch"));
            Assert.That(G.Player.View.Current, Is.EqualTo("PainCrouch"));
            Assert.That(G.Player.View.sr.sprite.name, Does.StartWith("Lu_PainCrouch_"));
        }

        [Test]
        public void Round8_PredatorFanStartsAtTheMirroredEyeAndEndsAtTheGround()
        {
            var predator = PredatorPatrol.Spawn(20f, 2f, 12f, 30f, false);
            try
            {
                var sensor = predator.transform.Find("EyeSensorFan");
                var body = predator.transform.Find("Body").GetComponent<SpriteRenderer>();
                var mesh = sensor.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(predator.transform.Find("Headlight"), Is.Null);
                Vector3 eye = predator.transform.InverseTransformPoint(body.transform.TransformPoint(new Vector3(
                    (body.sprite.pivot.x - 28.5f) / body.sprite.pixelsPerUnit,
                    (body.sprite.rect.height - 29.5f - body.sprite.pivot.y) / body.sprite.pixelsPerUnit)));
                Assert.That(Vector3.Distance(eye, mesh.vertices[0]), Is.LessThan(0.001f));
                Assert.That(mesh.vertices.Last().x, Is.EqualTo(3f + predator.sight).Within(0.001f));
                Assert.That(mesh.colors32[0].g, Is.GreaterThan(mesh.colors32[0].b));
            }
            finally { UnityEngine.Object.DestroyImmediate(predator.gameObject); }
        }

        [Test]
        public void Round7_LuHasSeparatePlayAndLabPoses()
        {
            var art = GameConfig.Load().GetArt("lu");
            var host = new GameObject("LabPoseAudit");
            try
            {
                var view = CharacterView.Create(host.transform, art);
                foreach (string state in new[] { "Crouch", "CrouchWalk", "PainCrouch", "PainRise", "TankStruggle", "Pressed" })
                    Assert.That(view.HasState(state), Is.True, state);
                Assert.That(art.controller.animationClips.Select(clip => clip.name),
                    Does.Contain("lu_PainCrouch").And.Contain("lu_Pressed"));
                foreach (string pose in new[] { "Descent", "Press", "Bent" })
                    Assert.That(Resources.Load<Sprite>("EW/Vfx/AureliusData" + pose), Is.Not.Null, pose);
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [TestCase(0f, 1f)]
        [TestCase(0.49f, 1f)]
        [TestCase(0.5f, 1f)]
        [TestCase(0.75f, 0.5f)]
        [TestCase(1f, 0f)]
        public void Round5_OutroKeepsInitialGainThroughHalf(float progress, float gain)
        {
            Assert.That(StoryEvents.OutroMusicGain(progress), Is.EqualTo(gain).Within(0.0001f));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Round5_CoopAttacksShareLaunchAndKeepLuStationary()
        {
            yield return Boot("ch5_grinder_op");
            yield return Until(() => StoryEvents.CoopTimingTrace.Any(line => line.StartsWith("3,impact,")), 130, "final pipe volley");
            var events = StoryEvents.CoopTimingTrace.Select(line => line.Split(',')).ToList();
            foreach (int stage in new[] { 1, 2, 3 })
            {
                var rows = events.Where(row => row[0] == stage.ToString()).ToList();
                var contact = rows.First(row => row[1] == "solution-contact");
                var lu = rows.Single(row => row[1] == "lu-fire");
                var ally = rows.Single(row => row[1] == "venelle-fire");
                var impact = rows.Single(row => row[1] == "impact");
                Assert.That(lu[2], Is.EqualTo(ally[2]), "same launch frame");
                Assert.That(contact[7], Is.EqualTo(impact[7]), "Lu world X");
                Assert.That(contact[8], Is.EqualTo(impact[8]), "Lu world Y");
                Assert.That(contact[5], Is.Not.EqualTo(impact[5]), "predator traveled during slow motion");
                Assert.That(ally[9], Is.EqualTo(stage == 3 ? "HugePipe" : lu[9]));
                Assert.That(int.Parse(impact[2]), Is.GreaterThan(int.Parse(lu[2])));
            }
            Assert.That(TimeCtl.Has("predator-coop"), Is.False);
            foreach (string line in StoryEvents.CoopTimingTrace) TestContext.WriteLine(line);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator Round4_IntroSkipCancelsDelayedMusic()
        {
            SceneManager.LoadScene("Title");
            yield return Until(() => GameObject.Find("TitleCanvas") != null, 10, "title");
            var title = SoundBank.I.cues.Single(c => c.id == "title");
            var action = title.actions.Single(a => a.sound == "bgm_intro");
            float original = action.delay;
            var playback = new List<string>();
            SoundDirector.PlaybackTrace = playback.Add;
            try
            {
                foreach (float skipAt in new[] { 0f, 0.1f, 0.5f, 1f })
                {
                    playback.Clear();
                    action.delay = 2f;
                    Cutscene.TestSkipFraction = skipAt / Cutscene.TestDefaultSeconds;
                    G.NewGame();
                    yield return Until(() => G.CurrentMapId == "P03" && !G.Loading, 30, "desktop");
                    yield return Secs(2.2f);
                    Assert.That(SoundDirector.I.HasPlayingSound("bgm", "bgm_intro"), Is.False);
                    Assert.That(playback.Any(e => e.Contains(",play,bgm_intro,")), Is.False, "skip at " + skipAt);
                    foreach (string line in playback) TestContext.WriteLine(line);
                    G.ReturnToTitle();
                    yield return Until(() => GameObject.Find("TitleCanvas") != null && G.State == null, 10, "title");
                }
            }
            finally
            {
                action.delay = original;
                Cutscene.TestSkipFraction = -1f;
                SoundDirector.PlaybackTrace = null;
            }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Round4_MeilinGlassPlaysOnceOnFirstEntrance()
        {
            var playback = new List<string>();
            SoundDirector.PlaybackTrace = playback.Add;
            try
            {
                yield return Boot("ch7_meilin");
                yield return Until(() => G.State.Has("m28_glass_cracked"), 40, "glass broken");
                // The same event instance can be reached by both entrance paths.
                StageBeat.BreakMeilinGlass(G);
                yield return Until(() => !Cutscene.Running && !G.InEvent, 50, "Meilin entrance finished");
                foreach (string line in playback) TestContext.WriteLine(line);
                Assert.That(playback.Count(e => e.Contains(",one-shot,sfx_glass_break,")), Is.EqualTo(1));
            }
            finally { SoundDirector.PlaybackTrace = null; }
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator Round4_LacrimosaKeepsSamePlaybackFromDialogueIntoFight()
        {
            var playback = new List<string>();
            string firstMusicLine = null;
            SoundDirector.PlaybackTrace = entry =>
            {
                playback.Add(entry);
                if (firstMusicLine == null && entry.Contains(",play,bgm_lacrimosa_ost,"))
                    firstMusicLine = SoundDirector.LastLine;
            };
            try
            {
                yield return Boot("ch9_lacrimosa");
                yield return Until(() => firstMusicLine != null, 60, "Lacrimosa departure line");
                Assert.That(SoundDirector.I.HasPlayingSound("bgm", "bgm_lacrimosa_ost"), Is.True);
                Assert.That(firstMusicLine, Is.EqualTo("n_t_arrive#18"));
                Assert.That(playback.Any(e => e.Contains(",play,suspicion,")), Is.True);
                yield return Until(() => UnityEngine.Object.FindAnyObjectByType<LacrimosaNotesBoss>() != null, 55, "fight");
                foreach (string line in playback) TestContext.WriteLine(line);
                Assert.That(playback.Count(e => e.Contains(",play,bgm_lacrimosa_ost,")), Is.EqualTo(1));
            }
            finally { SoundDirector.PlaybackTrace = null; }
        }

        [UnityTest, Timeout(20000)]
        public IEnumerator FP_PixelScreen_TransfersAndRestoresCameraTarget()
        {
            var first = new GameObject("Audit Camera A").AddComponent<Camera>();
            var second = new GameObject("Audit Camera B").AddComponent<Camera>();
            var original = new RenderTexture(8, 8, 0);
            try
            {
                first.targetTexture = original;
                var pixel = PixelScreen.Ensure();
                pixel.Attach(first);
                Assert.That(first.targetTexture, Is.Not.SameAs(original));
                pixel.Attach(second);
                Assert.That(first.targetTexture, Is.SameAs(original));
                UnityEngine.Object.DestroyImmediate(pixel.gameObject);
                Assert.That(second.targetTexture, Is.Null);
                yield return null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first.gameObject);
                UnityEngine.Object.DestroyImmediate(second.gameObject);
                UnityEngine.Object.DestroyImmediate(original);
            }
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator FP_LiftCrash_PosesAndAnimationCompleteInOrder()
        {
            yield return Boot("ch2_lift");
            yield return Until(() => G.UI.FadeAlpha < 0.99f && G.Companion != null, 6, "lift reveal");
            Assert.That(G.Player.View.Current, Is.EqualTo("Down"));
            Assert.That(G.Companion.View.Current, Is.EqualTo("Down"));
            yield return Until(() => G.Player.View.Current == "GetUp", 8, "Lu stands");
            Assert.That(G.Companion.View.Current, Is.EqualTo("Idle"));
            var animator = G.Player.View.animator;
            int state = Animator.StringToHash("GetUp");
            float furthest = 0f;
            while (G.Player.View.Current == "GetUp")
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.shortNameHash == state) furthest = Mathf.Max(furthest, info.normalizedTime);
                yield return null;
            }
            Assert.That(furthest, Is.GreaterThan(0.75f));
            yield return Until(() => G.State.Has("e2_crash_done") && !G.InEvent, 12, "lift event end");
            Assert.That(G.Player.Frozen, Is.False);
            Assert.That(G.Companion.HoldPose, Is.Null);
        }

        [UnityTest, Timeout(45000)]
        public IEnumerator FP_Sound_ResetDiscardsDelayedActions()
        {
            yield return Boot("ch3_net");
            var count = SoundDirector.Log.Count(x => x.Contains(" m44_start PlayOnce lu_dash "));
            SoundDirector.Fire("map:M44");
            SoundDirector.ResetAll(0.01f);
            yield return Secs(0.65f);
            Assert.That(SoundDirector.Log.Count(x => x.Contains(" m44_start PlayOnce lu_dash ")), Is.EqualTo(count));
        }

        static List<string> PauseItems()
        {
            var go = GameObject.Find("Pause");
            if (go == null) return new List<string>();
            return go.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text.TrimStart('▶', ' ').Trim()).Where(t => !string.IsNullOrEmpty(t)).ToList();
        }

        // ============================================================ ESC 메뉴
        /// <summary>
        /// ESC 메뉴: '기록'과 '기술 장착'이 없다. 10번 열고 닫아도 시간 배율 1, 게임 조작 상태로 돌아온다.
        /// 기술 슬롯은 기본 배치(Q 톡!, E 간섭, R 방전, F 전선)이고, 메뉴를 닫은 뒤 Q(톡!)가 실제로 쓰인다 (쿨다운이 돈다).
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator FP_Esc_RecordAndLoadoutRemoved_OpenCloseRestores()
        {
            yield return Boot("ch3_net");
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            yield return Until(() => !Cutscene.Running && G.FieldInputAllowed, 90, "조작 가능");
            GameInput.Virtual.Skip = false;
            List<string> items = null;
            for (int k = 0; k < 10; k++)
            {
                GameInput.Virtual.Tap(Act.Cancel);
                yield return Until(() => GameInput.Context == InputCtx.Pause, 5, "일시정지 열림 " + k);
                yield return null;
                if (items == null) items = PauseItems();
                Assert.That(Time.timeScale, Is.EqualTo(0f).Within(1e-4f), "메뉴 중 일시정지");
                GameInput.Virtual.Tap(Act.Cancel);
                yield return Until(() => G.FieldInputAllowed && GameInput.Context == InputCtx.Gameplay, 5, "일시정지 닫힘 " + k);
                Assert.That(Time.timeScale, Is.EqualTo(1f), "닫은 뒤 시간 배율 " + k);
                yield return null;   // Destroy 는 프레임 끝에 반영된다
                Assert.That(GameObject.Find("Pause"), Is.Null, "메뉴 오브젝트 없음 " + k);
            }
            Report("ESC 메뉴 항목: " + string.Join(", ", items));
            Assert.That(items, Does.Not.Contain("기록"));
            Assert.That(items, Does.Not.Contain("기술 장착"));
            Assert.That(items, Does.Contain("아이템")); Assert.That(items, Does.Contain("설정")); Assert.That(items, Does.Contain("타이틀로"));
            Assert.That(G.State.D.slots.Take(4).ToArray(), Is.EqualTo(PlayerSkills.DefaultSlots), "기본 슬롯");
            // 메뉴를 닫은 뒤 기술이 그대로 쓰인다
            var sk = G.Player.Skills;
            yield return Secs(0.5f);
            GameInput.Virtual.Tap(Act.Skill1);
            yield return null; yield return null; yield return null;
            Assert.That(sk.CooldownLeft("tok"), Is.GreaterThan(0f), "Q 톡! 사용");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }
            // ============================================================ 사운드 (Docs/설정/사운드 설정.md)
        /// <summary>
        /// 실제 입력 경로(가상 키)로: 걷기 -> 걷는 소리 채널이 울리고 멈추면 꺼진다, 점프 -> code:lu_jump, Q -> code:skill_q.
        /// AudioManager 와 SoundDirector 는 하나씩만 있고, 기본 환경음(3. 연구실 소리)이 lab 채널에서 돈다. 일시정지 중에는 발소리가 나지 않는다.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator FP_Sound_RealInput_StepsJumpSkill_SingleManager()
        {
            yield return Boot("ch3_net");
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            yield return Until(() => !Cutscene.Running && G.FieldInputAllowed, 90, "조작 가능");
            GameInput.Virtual.Skip = false;
            Assert.That(SoundDirector.Active, Is.True, "SoundBank 사용 중");
            Assert.That(UnityEngine.Object.FindObjectsByType<AudioManager>().Length, Is.EqualTo(1), "AudioManager 하나");
            Assert.That(UnityEngine.Object.FindObjectsByType<SoundDirector>().Length, Is.EqualTo(1), "SoundDirector 하나");
            var d = SoundDirector.I;
            Assert.That(d.ChannelSound("lab"), Is.EqualTo("lab_room"), "모든 맵 기본 환경음");
            SoundDirector.FiredTriggers.Clear();
            // 걷기
            GameInput.Virtual.Hold(Act.Right, true);
            yield return Secs(0.8f);
            bool walking = d.IsPlaying("lu_walk");
            GameInput.Virtual.Hold(Act.Right, false);
            yield return Secs(0.4f);
            bool stopped = !d.IsPlaying("lu_walk");
            Report("사운드 걷기: 걷는 중 " + walking + ", 멈춘 뒤 꺼짐 " + stopped + ", 신호 " + string.Join(",", SoundDirector.FiredTriggers));
            Assert.That(walking, Is.True, "걷는 동안 루 걷는 소리");
            Assert.That(stopped, Is.True, "멈추면 걷는 소리 끔");
            // 점프, Q
            GameInput.Virtual.Tap(Act.Jump);
            yield return Secs(0.6f);
            Assert.That(SoundDirector.FiredTriggers, Does.Contain("code:lu_jump"), "점프 소리 신호");
            GameInput.Virtual.Tap(Act.Skill1);
            yield return Secs(0.3f);
            Assert.That(SoundDirector.FiredTriggers, Does.Contain("code:skill_q"), "Q 소리 신호");
            Assert.That(SoundDirector.Log.Any(l => l.Contains(" skill_q PlayOnce lu_q")), Is.True, "Q 신호가 루 q키 음원을 냈다");
            // 일시정지 중 걷기 키: 발소리 없음
            GameInput.Virtual.Tap(Act.Cancel);
            yield return Until(() => GameInput.Context == InputCtx.Pause, 5, "일시정지");
            GameInput.Virtual.Hold(Act.Right, true);
            for (int i = 0; i < 20; i++) yield return null;
            bool pausedSteps = d.IsPlaying("lu_walk");
            GameInput.Virtual.Hold(Act.Right, false);
            GameInput.Virtual.Tap(Act.Cancel);
            yield return Until(() => G.FieldInputAllowed && GameInput.Context == InputCtx.Gameplay, 5, "닫힘");
            Assert.That(pausedSteps, Is.False, "일시정지 중 발소리 없음");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(d.ActiveSourceCount, Is.LessThanOrEqualTo(40), "소리 소스가 쌓이지 않는다");
        }

        /// <summary>
        /// 대사 줄 신호: n_b_talk 의 5번째 줄("개조된 실험체 루... 맞지?")에서 낌새 소리가 켜진다 (Game.Say -> line:id#번호).
        /// 진행 플래그 조건: map:M50 의 낌새 배경음은 k_ready 전에만 켜진다.
        /// </summary>
        [UnityTest, Timeout(240000)]
        public IEnumerator FP_Sound_LineCueAndFlagConditions()
        {
            yield return Boot("ch3_net");
            GameInput.AutoAdvance = true; GameInput.Virtual.Skip = true;
            yield return Until(() => !Cutscene.Running && G.FieldInputAllowed, 90, "조작 가능");
            var d = SoundDirector.I;
            d.StopAllChannels(0f);
            yield return null;
            SoundDirector.FiredTriggers.Clear();
            bool done = false;
            G.StartCoroutine(SayThen("n_b_talk", () => done = true));
            yield return Until(() => done, 30, "대사 끝");
            GameInput.Virtual.Skip = false;
            Assert.That(SoundDirector.FiredTriggers, Does.Contain("line:n_b_talk#4"), "대사 5번째 줄 신호");
            Assert.That(SoundDirector.FiredTriggers, Does.Contain("say:n_b_talk"), "대사 시작 신호");
            Assert.That(d.ChannelSound("suspicion"), Is.EqualTo("suspicion"), "낌새 소리 채널");
            d.StopAllChannels(0f);
            yield return null;
            G.State.Set("k_ready", false);
            SoundDirector.Fire("map:M50");
            yield return null;
            bool before = d.ChannelSound("suspicion") == "suspicion";
            d.StopAllChannels(0f);
            yield return null;
            G.State.Set("k_ready");
            SoundDirector.Fire("map:M50");
            yield return null;
            bool after = d.IsPlaying("suspicion");
            Report("사운드 조건: k_ready 전 낌새 " + before + ", 뒤 " + after);
            Assert.That(before, Is.True, "k_ready 전에는 M50 낌새 배경음");
            Assert.That(after, Is.False, "k_ready 뒤에는 M50 낌새 배경음을 켜지 않는다");
        }

        static IEnumerator SayThen(string id, Action done) { yield return G.Say(id); done(); }
    }
}
