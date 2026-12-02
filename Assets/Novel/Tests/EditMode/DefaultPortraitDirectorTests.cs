#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Novel.Assets;
using Novel.Runtime;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Novel.Tests
{
    public sealed class DefaultPortraitDirectorTests
    {
        // View 呼び出しを記録するフェイク。 順序保持で「先に旧 cast 退場 → SwitchLayout → 新 cast 表示」を検証できる
        private sealed class RecordingPortraitChannel : IPortraitChannel
        {
            public readonly List<string> Calls = new();
            public UniTask SwitchLayoutAsync(PortraitLayout layout, CancellationToken ct)
            {
                Calls.Add($"switch:{layout.Id}");
                return UniTask.CompletedTask;
            }
            public UniTask ShowAsync(int slotIndex, ResolvedSprite portrait, CancellationToken ct)
            {
                Calls.Add($"show:{slotIndex}:{portrait.Key}");
                return UniTask.CompletedTask;
            }
            public UniTask HideAsync(int slotIndex, CancellationToken ct)
            {
                Calls.Add($"hide:{slotIndex}");
                return UniTask.CompletedTask;
            }
            public void HideAllImmediate() => Calls.Add("hideAll");
        }

        // 立ち絵を slot 間で動かせる View のフェイク。移動は switch:<layout>:<旧>><新> で記録する
        private sealed class MovingPortraitChannel : IPortraitChannel
        {
            public readonly List<string> Calls = new();
            public bool MovesBetweenSlots => true;
            public UniTask SwitchLayoutAsync(PortraitLayout layout, CancellationToken ct)
            {
                Calls.Add($"switch:{layout.Id}");
                return UniTask.CompletedTask;
            }
            public UniTask SwitchLayoutAsync(PortraitLayout layout, IReadOnlyDictionary<int, int> moves, CancellationToken ct)
            {
                var pairs = new List<string>();
                foreach (var move in moves) pairs.Add($"{move.Key}>{move.Value}");
                pairs.Sort(System.StringComparer.Ordinal);
                Calls.Add($"switch:{layout.Id}:{string.Join(",", pairs)}");
                return UniTask.CompletedTask;
            }
            public UniTask ShowAsync(int slotIndex, ResolvedSprite portrait, CancellationToken ct)
            {
                Calls.Add($"show:{slotIndex}:{portrait.Key}");
                return UniTask.CompletedTask;
            }
            public UniTask HideAsync(int slotIndex, CancellationToken ct)
            {
                Calls.Add($"hide:{slotIndex}");
                return UniTask.CompletedTask;
            }
            public void HideAllImmediate() => Calls.Add("hideAll");
        }

        // Hide を外から終わらせるまで待たせるフェイク。どの Hide が同時に走り出したかを確かめる
        private sealed class GatedHidePortraitChannel : IPortraitChannel
        {
            public readonly List<string> Calls = new();
            public readonly UniTaskCompletionSource Gate = new();
            public UniTask SwitchLayoutAsync(PortraitLayout layout, CancellationToken ct)
            {
                Calls.Add($"switch:{layout.Id}");
                return UniTask.CompletedTask;
            }
            public UniTask ShowAsync(int slotIndex, ResolvedSprite portrait, CancellationToken ct)
            {
                Calls.Add($"show:{slotIndex}:{portrait.Key}");
                return UniTask.CompletedTask;
            }
            public UniTask HideAsync(int slotIndex, CancellationToken ct)
            {
                Calls.Add($"hide:{slotIndex}");
                return Gate.Task;
            }
            public void HideAllImmediate() => Calls.Add("hideAll");
        }

        private readonly List<UnityEngine.Object> _created = new();

        // EditMode では生成した Sprite/Texture が leaked objects として警告されるため明示的に破棄する
        [TearDown]
        public void TearDown()
        {
            foreach (var o in _created) UnityEngine.Object.DestroyImmediate(o);
            _created.Clear();
        }

        // Director は受けた立ち絵をそのまま実装へ流すため、記録・検証用にキー付きで作る
        private ResolvedSprite NamedSprite(string name)
        {
            var texture = new UnityEngine.Texture2D(1, 1);
            var sprite = UnityEngine.Sprite.Create(texture, new UnityEngine.Rect(0, 0, 1, 1), UnityEngine.Vector2.zero);
            sprite.name = name;
            _created.Add(texture);
            _created.Add(sprite);
            return new ResolvedSprite(name, sprite);
        }

        // 配列形式 (cast を順番で 0..N-1 に割り当て) で stage 宣言したあと、 portrait 呼び出しが該当 slot に解決される
        [UnityTest]
        public IEnumerator StageArrayCast_でportraitが正しいslotに解決される() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Trio, new[] { "taylor", "kii", "protagonist" }, CancellationToken.None);
            await director.ShowAsync("kii", NamedSprite("worry"), CancellationToken.None);

            Assert.Contains("switch:trio", view.Calls);
            Assert.Contains("show:1:worry", view.Calls);
        });

        // hash 形式 (明示 index 指定) でも cast が正しく適用される
        [UnityTest]
        public IEnumerator StageDictCast_でindex明示が反映される() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            var cast = new Dictionary<string, int> { ["taylor"] = 2, ["kii"] = 0, ["protagonist"] = 1 };
            await director.StageAsync(PortraitLayout.Trio, cast, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);

            Assert.Contains("show:2:smile", view.Calls);
        });

        // IsStaged は stage 宣言 / exit / clear_stage に追従して cast 在籍を返す
        [UnityTest]
        public IEnumerator IsStaged_がcast在籍に追従する() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            Assert.IsFalse(director.IsStaged("taylor"));

            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            Assert.IsTrue(director.IsStaged("taylor"));
            Assert.IsTrue(director.IsStaged("kii"));
            Assert.IsFalse(director.IsStaged("cyan"));

            await director.ExitAsync("kii", CancellationToken.None);
            Assert.IsFalse(director.IsStaged("kii"));

            await director.ClearStageAsync(CancellationToken.None);
            Assert.IsFalse(director.IsStaged("taylor"));
        });

        // Stage 切替時: 旧 cast に居て新 cast にいないキャラは Hide (退場)、 layout は SwitchLayout で切替
        [UnityTest]
        public IEnumerator Stage切替で旧castにのみあるキャラがHideされる() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Trio, new[] { "taylor", "kii", "protagonist" }, CancellationToken.None);
            view.Calls.Clear();
            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);

            // protagonist は旧 cast の slot 2 にいたので Hide される。 順序 (Hide → SwitchLayout) も担保する
            var hideIdx = view.Calls.IndexOf("hide:2");
            var switchIdx = view.Calls.IndexOf("switch:pair");
            Assert.GreaterOrEqual(hideIdx, 0, "退場キャラの Hide が発火していない");
            Assert.GreaterOrEqual(switchIdx, 0, "SwitchLayout が発火していない");
            Assert.Less(hideIdx, switchIdx, "Hide は SwitchLayout より前に呼ばれるべき");
        });

        // 未宣言キャラの portrait は slot 0 にフォールバック (警告ログは想定挙動なので吸収)
        [UnityTest]
        public IEnumerator 未宣言キャラのportraitはslot0にフォールバック() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("stranger.*stage cast"));
            await director.ShowAsync("stranger", NamedSprite("neutral"), CancellationToken.None);

            Assert.Contains("show:0:neutral", view.Calls);
        });

        // Stage 未宣言で portrait が呼ばれたら暗黙 single レイアウト + SwitchLayout を View に通知 + slot 0 で表示
        [UnityTest]
        public IEnumerator Stage未宣言でportraitが呼ばれると暗黙singleにフォールバック() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("stage 宣言なし"));
            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("stage cast"));
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);

            // View にも SwitchLayout(single) が伝わってから ShowAsync が走ることを順序込みで担保 (single の slot が未確保のまま Show される不整合を防ぐ)
            var switchIdx = view.Calls.IndexOf("switch:single");
            var showIdx = view.Calls.IndexOf("show:0:smile");
            Assert.GreaterOrEqual(switchIdx, 0, "SwitchLayout(single) が発火していない");
            Assert.GreaterOrEqual(showIdx, 0, "ShowAsync が発火していない");
            Assert.Less(switchIdx, showIdx, "SwitchLayout は ShowAsync より前に呼ばれるべき");
        });

        // 残留キャラの slot index が Stage 切替で変わった場合: 旧 slot を Hide してから SwitchLayout、 そのあと新 slot で再 Show する
        // (View 側に重複表示が残らないことの回帰防止)
        [UnityTest]
        public IEnumerator 同一slotへの同一キー再表示はViewを呼ばない() => UniTask.ToCoroutine(async () =>
        {
            // say ごとに既定立ち絵が来るため、 表示時にフェードする View で演出が毎行再発火してしまう
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Single, new[] { "taylor" }, CancellationToken.None);
            var portrait = NamedSprite("smile");
            await director.ShowAsync("taylor", portrait, CancellationToken.None);
            view.Calls.Clear();

            await director.ShowAsync("taylor", portrait, CancellationToken.None);

            Assert.That(view.Calls, Is.Empty);
            Assert.IsTrue(director.IsShowing("taylor", "smile"));
        });

        [UnityTest]
        public IEnumerator stage再宣言で退場したキャラは同じ立ち絵で戻ると再表示される() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);
            var portrait = NamedSprite("smile");

            await director.StageAsync(PortraitLayout.Single, new[] { "taylor" }, CancellationToken.None);
            await director.ShowAsync("taylor", portrait, CancellationToken.None);

            // stage 再宣言で退場 → 同じ slot へ再登場
            await director.StageAsync(PortraitLayout.Single, new[] { "kii" }, CancellationToken.None);
            await director.StageAsync(PortraitLayout.Single, new[] { "taylor" }, CancellationToken.None);
            view.Calls.Clear();

            await director.ShowAsync("taylor", portrait, CancellationToken.None);

            Assert.That(view.Calls, Is.EqualTo(new[] { "show:0:smile" }));
        });

        // cast 外の portrait は slot 0 にフォールバックするため、 元から slot 0 にいたキャラは画面から消える
        // 白紙化の後に同じ stage と立ち絵を宣言し直したとき、 表示の記録が残っていると重複判定に潰されて出せない
        [UnityTest]
        public IEnumerator ResetStageの後は同じstageと立ち絵で再表示される() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);
            await director.StageAsync(PortraitLayout.Single, new[] { "kii" }, CancellationToken.None);
            await director.ShowAsync("kii", NamedSprite("worry"), CancellationToken.None);

            director.ResetStage();
            Assert.IsFalse(director.IsStaged("kii"));
            await director.StageAsync(PortraitLayout.Single, new[] { "kii" }, CancellationToken.None);
            await director.ShowAsync("kii", NamedSprite("worry"), CancellationToken.None);

            var afterReset = view.Calls.GetRange(view.Calls.IndexOf("hideAll"), view.Calls.Count - view.Calls.IndexOf("hideAll"));
            Assert.Contains("show:0:worry", afterReset);
        });

        [UnityTest]
        public IEnumerator slotを奪われたキャラは表示中とみなされない() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Single, new[] { "taylor" }, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);

            LogAssert.Expect(UnityEngine.LogType.Warning, new Regex("stage cast に含まれていません"));
            await director.ShowAsync("stranger", NamedSprite("mask"), CancellationToken.None);

            Assert.IsFalse(director.HasPortrait("taylor"));
            Assert.IsTrue(director.HasPortrait("stranger"));
        });

        [UnityTest]
        public IEnumerator 別キーへの差し替えは再表示される() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Single, new[] { "taylor" }, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);
            view.Calls.Clear();

            await director.ShowAsync("taylor", NamedSprite("angry"), CancellationToken.None);

            Assert.That(view.Calls, Is.EqualTo(new[] { "show:0:angry" }));
        });

        [UnityTest]
        public IEnumerator Stage切替で残留キャラのslot変更時に旧slotHideと新slot再Showが走る() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);
            view.Calls.Clear();

            // taylor (0→1) / kii (1→0) を入替える
            var newCast = new System.Collections.Generic.Dictionary<string, int> { ["taylor"] = 1, ["kii"] = 0 };
            await director.StageAsync(PortraitLayout.Pair, newCast, CancellationToken.None);

            // taylor は旧 slot 0 を Hide してから SwitchLayout 後に新 slot 1 で smile を再 Show
            var hideIdx = view.Calls.IndexOf("hide:0");
            var switchIdx = view.Calls.IndexOf("switch:pair");
            var reshowIdx = view.Calls.IndexOf("show:1:smile");
            Assert.GreaterOrEqual(hideIdx, 0, "旧 slot Hide が発火していない");
            Assert.GreaterOrEqual(switchIdx, 0, "SwitchLayout が発火していない");
            Assert.GreaterOrEqual(reshowIdx, 0, "新 slot での再 Show が発火していない");
            Assert.Less(hideIdx, switchIdx, "Hide は SwitchLayout より前");
            Assert.Less(switchIdx, reshowIdx, "再 Show は SwitchLayout より後");
        });

        // 立ち絵を動かせる View へは、slot を移る表示中のキャラを消さずに移動として渡し、移動先で表示中とみなす
        [UnityTest]
        public IEnumerator 動かせるViewへはslot変更を消さずに移動として渡す() => UniTask.ToCoroutine(async () =>
        {
            var view = new MovingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);
            await director.ShowAsync("kii", NamedSprite("neutral"), CancellationToken.None);
            view.Calls.Clear();

            var newCast = new System.Collections.Generic.Dictionary<string, int> { ["taylor"] = 1, ["kii"] = 0 };
            await director.StageAsync(PortraitLayout.Pair, newCast, CancellationToken.None);

            Assert.That(view.Calls, Is.EqualTo(new[] { "switch:pair:0>1,1>0" }));
            Assert.IsTrue(director.IsShowing("taylor", "smile"));
            Assert.IsTrue(director.IsShowing("kii", "neutral"));
        });

        // 立ち絵を動かせる View へは、退場も Hide を待たずに移動と同じ SwitchLayout で渡し、残るキャラと同時に消させる
        [UnityTest]
        public IEnumerator 動かせるViewへは退場を移動と同じ切替で渡す() => UniTask.ToCoroutine(async () =>
        {
            var view = new MovingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);
            await director.ShowAsync("kii", NamedSprite("neutral"), CancellationToken.None);
            view.Calls.Clear();

            await director.StageAsync(PortraitLayout.Single, new[] { "taylor" }, CancellationToken.None);

            Assert.That(view.Calls, Is.EqualTo(new[] { "switch:single:1>-1" }));
            Assert.IsFalse(director.HasPortrait("kii"));
            Assert.IsTrue(director.IsShowing("taylor", "smile"));
        });

        // Exit でキャラが cast から外れ、 該当 slot が Hide される
        [UnityTest]
        public IEnumerator Exit指定キャラがHideされcastから外れる() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Trio, new[] { "taylor", "kii", "protagonist" }, CancellationToken.None);
            view.Calls.Clear();
            await director.ExitAsync("kii", CancellationToken.None);

            Assert.Contains("hide:1", view.Calls);
            Assert.IsFalse(director.CurrentCast.ContainsKey("kii"));
        });

        // ClearStage で全 cast が Hide され空になる (layout はリセットされない)
        [UnityTest]
        public IEnumerator ClearStageで全castがHideされ空になる() => UniTask.ToCoroutine(async () =>
        {
            var view = new RecordingPortraitChannel();
            var director = new DefaultPortraitDirector(view);

            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            view.Calls.Clear();
            await director.ClearStageAsync(CancellationToken.None);

            Assert.Contains("hide:0", view.Calls);
            Assert.Contains("hide:1", view.Calls);
            Assert.AreEqual(0, director.CurrentCast.Count);
            // layout は維持される (突然真っさらにならないように)
            Assert.AreEqual("pair", director.CurrentLayout.Id);
        });
        // clear_stage は全員の Hide を同時に走らせ、1 人目の退場を待ってから 2 人目を消さない
        [UnityTest]
        public IEnumerator ClearStageは全員のHideを同時に始める() => UniTask.ToCoroutine(async () =>
        {
            var view = new GatedHidePortraitChannel();
            var director = new DefaultPortraitDirector(view);
            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);

            var clearing = director.ClearStageAsync(CancellationToken.None);

            CollectionAssert.IsSubsetOf(new[] { "hide:0", "hide:1" }, view.Calls, "1 人目の Hide が終わる前に 2 人目の Hide も始まる");
            Assert.That(clearing.Status, Is.EqualTo(UniTaskStatus.Pending), "全員の Hide が終わるまでは完了しない");
            view.Gate.TrySetResult();
            await clearing;
        });

        // 移動を扱えない View でも、stage 切替の退場は全員同時に始め、全員消えてから構図を切り替える
        [UnityTest]
        public IEnumerator Stage切替の退場は全員同時に始まる() => UniTask.ToCoroutine(async () =>
        {
            var view = new GatedHidePortraitChannel();
            var director = new DefaultPortraitDirector(view);
            await director.StageAsync(PortraitLayout.Pair, new[] { "taylor", "kii" }, CancellationToken.None);
            await director.ShowAsync("taylor", NamedSprite("smile"), CancellationToken.None);
            await director.ShowAsync("kii", NamedSprite("neutral"), CancellationToken.None);
            view.Calls.Clear();

            var staging = director.StageAsync(PortraitLayout.Single, new[] { "protagonist" }, CancellationToken.None);

            CollectionAssert.AreEquivalent(new[] { "hide:0", "hide:1" }, view.Calls, "退場は同時に始まり、構図の切替はまだ");
            view.Gate.TrySetResult();
            await staging;
            Assert.That(view.Calls[^1], Is.EqualTo("switch:single"));
        });
    }
}
