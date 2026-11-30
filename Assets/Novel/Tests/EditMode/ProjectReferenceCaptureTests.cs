#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Novel.Assets;
using Novel.Editor;
using Novel.Integration;
using Novel.Runtime;
using NUnit.Framework;
using VContainer;

namespace Novel.Tests
{
    // project-reference ADR: RegisterNovelKitCore の build callback が「実際に配線されたチャンネル」
    // (後勝ち差し替え込み) から音キー/構図の目録をキャプチャする契約を固定する
    public sealed class ProjectReferenceCaptureTests
    {
        private sealed class StubView : INovelView
        {
            public UniTask ShowMessageAsync(NovelLine line, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask<int> ShowChoicesAsync(IReadOnlyList<string> options, CancellationToken ct) => UniTask.FromResult(0);
            public void SetMessageWindowVisible(bool visible) { }
            public void ClearMessage() { }
        }

        private sealed class StubCatalog : ICharacterCatalog
        {
            public bool TryGet(string speakerId, out CharacterEntry entry)
            {
                entry = default;
                return false;
            }

            public IEnumerable<CharacterKeyInfo> EnumerateEntries() => System.Array.Empty<CharacterKeyInfo>();
        }

        private sealed class StubSource : IScenarioSource
        {
            public UniTask<byte[]?> LoadBytecodeAsync(string scenarioKey, CancellationToken ct)
                => UniTask.FromResult<byte[]?>(null);
        }

        private sealed class EnumeratingAudioChannel : IAudioChannel
        {
            public UniTask PlaySeAsync(string seKey, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask PlaySeLoopAsync(string seKey, float interval, int count, CancellationToken ct) => UniTask.CompletedTask;
            public void PlayBgm(string bgmKey) { }
            public void StopBgm() { }

            public IEnumerable<AudioKeyInfo> EnumerateKeys()
            {
                yield return new AudioKeyInfo("daily", AudioKeyKind.Bgm, "日常シーン");
                yield return new AudioKeyInfo("door_open", AudioKeyKind.Se);
            }
        }

        private sealed class EnumeratingWorldEffectSink : IWorldEffectSink
        {
            public UniTask DispatchAsync(IWorldEffect effect, CancellationToken ct) => UniTask.CompletedTask;
            public IEnumerable<WorldEffectKeyInfo> EnumerateKeys()
            {
                yield return new WorldEffectKeyInfo("time_lapse", "時間経過");
            }
        }

        private sealed class EnumeratingPortraitChannel : IPortraitChannel
        {
            public UniTask SwitchLayoutAsync(PortraitLayout layout, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask ShowAsync(int slotIndex, ResolvedSprite portrait, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask HideAsync(int slotIndex, CancellationToken ct) => UniTask.CompletedTask;
            public void HideAllImmediate() { }

            public IEnumerable<StageLayoutInfo> EnumerateLayouts()
            {
                yield return new StageLayoutInfo("meeting", 6, "会議室");
            }
        }

        private sealed class EnumeratingCatalog : ICharacterCatalog
        {
            public bool TryGet(string speakerId, out CharacterEntry entry)
            {
                entry = default;
                return false;
            }

            public IEnumerable<CharacterKeyInfo> EnumerateEntries()
            {
                yield return new CharacterKeyInfo("aria", "アリア", "Characters/aria/default");
                yield return new CharacterKeyInfo("noise", "ノイズ");
            }
        }

        private static ContainerBuilder MakeBuilder()
        {
            var builder = new ContainerBuilder();
            builder.RegisterNovelKitCore();
            builder.RegisterInstance<INovelView>(new StubView());
            builder.RegisterInstance<ICharacterCatalog>(new StubCatalog());
            builder.RegisterInstance<IScenarioSource>(new StubSource());
            return builder;
        }

        [Test]
        public void 初回再生時に後勝ち登録したチャンネルの目録をキャプチャする()
        {
            var builder = MakeBuilder();
            builder.RegisterInstance<IAudioChannel>(new EnumeratingAudioChannel());
            builder.RegisterInstance<IPortraitChannel>(new EnumeratingPortraitChannel());

            using var container = builder.Build();
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot!.AudioChannelType, Is.EqualTo(nameof(EnumeratingAudioChannel)));
            Assert.That(snapshot.PortraitChannelType, Is.EqualTo(nameof(EnumeratingPortraitChannel)));

            var bgm = snapshot.AudioKeys.Single(k => k.Kind == AudioKeyKind.Bgm);
            Assert.That(bgm.Key, Is.EqualTo("daily"));
            Assert.That(bgm.Note, Is.EqualTo("日常シーン"));
            Assert.That(snapshot.AudioKeys.Single(k => k.Kind == AudioKeyKind.Se).Key, Is.EqualTo("door_open"));

            var layout = snapshot.Layouts.Single();
            Assert.That(layout.Id, Is.EqualTo("meeting"));
            Assert.That(layout.SlotCount, Is.EqualTo(6));
        }

        [Test]
        public void 初回再生時に配線されたスプライトローダのrootをキャプチャする()
        {
            var builder = MakeBuilder();
            builder.RegisterInstance<ISpriteLoader>(new ResourcesSpriteLoader("Novel/"));

            using var container = builder.Build();
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest;
            Assert.That(snapshot!.SpriteLoaderType, Is.EqualTo(nameof(ResourcesSpriteLoader)));
            Assert.That(snapshot.SpriteKeyPrefix, Is.EqualTo("Novel/"));
        }

        [Test]
        public void ISpriteKeyPrefixを実装しないローダのrootは不明として扱う()
        {
            using var container = MakeBuilder().Build();   // 既定は NullSpriteLoader (root を名乗らない)
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest;
            Assert.That(snapshot!.SpriteLoaderType, Is.EqualTo(nameof(NullSpriteLoader)));
            Assert.That(snapshot.SpriteKeyPrefix, Is.Null);
        }

        [Test]
        public void 初回再生時にコード実装カタログのキャラ目録をキャプチャする()
        {
            var builder = new ContainerBuilder();
            builder.RegisterNovelKitCore();
            builder.RegisterInstance<INovelView>(new StubView());
            builder.RegisterInstance<ICharacterCatalog>(new EnumeratingCatalog());
            builder.RegisterInstance<IScenarioSource>(new StubSource());

            using var container = builder.Build();
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot!.CharacterCatalogType, Is.EqualTo(nameof(EnumeratingCatalog)));
            var aria = snapshot.Characters.Single(c => c.Id == "aria");
            Assert.That(aria.DisplayName, Is.EqualTo("アリア"));
            Assert.That(aria.DefaultPortraitKey, Is.EqualTo("Characters/aria/default"));
            Assert.That(snapshot.Characters.Single(c => c.Id == "noise").DefaultPortraitKey, Is.Null);
        }

        [Test]
        public void 既定のNull実装は空キーと標準構図をキャプチャする()
        {
            var builder = MakeBuilder();   // IAudioChannel は NullAudioChannel / IPortraitChannel は NullPortraitChannel のまま

            using var container = builder.Build();
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest;
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot!.AudioKeys, Is.Empty);
            Assert.That(snapshot.Characters, Is.Empty);   // StubCatalog は空目録を明示的に返す
            Assert.That(snapshot.Layouts.Select(l => l.Id),
                Is.EqualTo(new[] { "single", "pair", "trio", "quad", "penta" }));
            Assert.That(snapshot.Layouts.Select(l => l.SlotCount), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
        }

        // ---- エディタ側ストアの種別マージ (novel 未配線スコープのビルドがキャプチャ済みの目録を消さない契約) ----
        // なお本ファイルの Build() を含む Edit Mode のコンテナビルドは、ストア側の Play Mode ガードにより永続化されない

        private static NovelProjectCapture.Snapshot Snap(
            AudioKeyInfo[] audio, StageLayoutInfo[] layouts, CharacterKeyInfo[] characters,
            string audioType, string portraitType, string catalogType,
            string spriteLoaderType = "", string? spriteKeyPrefix = null, CommandKeyInfo[]? commands = null,
            WorldEffectKeyInfo[]? worldEffectKeys = null, string worldEffectSinkType = "") =>
            new(audio, layouts, characters, audioType, portraitType, catalogType, System.DateTime.Now,
                spriteLoaderType, spriteKeyPrefix, commands, null, worldEffectKeys, worldEffectSinkType);

        private static NovelProjectCapture.Snapshot RealCapture() => Snap(
            new[] { new AudioKeyInfo("daily", AudioKeyKind.Bgm, "日常シーン") },
            new[] { new StageLayoutInfo("meeting", 6, "会議室") },
            new[] { new CharacterKeyInfo("aria", "アリア", "Characters/aria/default") },
            "GameAudioChannel", "GamePortraitChannel", "GameCatalog", "ResourcesSpriteLoader", "Novel/");

        [Test]
        public void 空の種別は以前のキャプチャを消さない()
        {
            // 既定実装のままのスコープ相当 (音キー空・キャラ空・標準構図)
            var empty = Snap(
                System.Array.Empty<AudioKeyInfo>(), StageLayoutInfo.Defaults.ToArray(),
                System.Array.Empty<CharacterKeyInfo>(),
                "NullAudioChannel", "NullPortraitChannel", "");

            var merged = ProjectReferenceCaptureStore.MergeForTest(RealCapture(), empty);

            Assert.That(merged.AudioKeys.Single().Key, Is.EqualTo("daily"));
            Assert.That(merged.AudioKeys.Single().Note, Is.EqualTo("日常シーン"));
            Assert.That(merged.AudioChannelType, Is.EqualTo("GameAudioChannel"));
            Assert.That(merged.Characters.Single().Id, Is.EqualTo("aria"));
            Assert.That(merged.Characters.Single().DefaultPortraitKey, Is.EqualTo("Characters/aria/default"));
            Assert.That(merged.CharacterCatalogType, Is.EqualTo("GameCatalog"));
            Assert.That(merged.Layouts.Single().Id, Is.EqualTo("meeting"));
            Assert.That(merged.PortraitChannelType, Is.EqualTo("GamePortraitChannel"));
        }

        [Test]
        public void 実データ付きの種別は新しいキャプチャで置き換わる()
        {
            var incoming = Snap(
                new[] { new AudioKeyInfo("battle", AudioKeyKind.Bgm) },
                new[] { new StageLayoutInfo("duo_wide", 2) },
                new[] { new CharacterKeyInfo("noise", "ノイズ") },
                "NewAudioChannel", "NewPortraitChannel", "NewCatalog");

            var merged = ProjectReferenceCaptureStore.MergeForTest(RealCapture(), incoming);

            Assert.That(merged.AudioKeys.Single().Key, Is.EqualTo("battle"));
            Assert.That(merged.AudioChannelType, Is.EqualTo("NewAudioChannel"));
            Assert.That(merged.Characters.Single().Id, Is.EqualTo("noise"));
            Assert.That(merged.Characters.Single().DefaultPortraitKey, Is.Null);
            Assert.That(merged.CharacterCatalogType, Is.EqualTo("NewCatalog"));
            Assert.That(merged.Layouts.Single().Id, Is.EqualTo("duo_wide"));
            Assert.That(merged.PortraitChannelType, Is.EqualTo("NewPortraitChannel"));
        }

        [Test]
        public void 初回キャプチャは標準構図でもそのまま採用する()
        {
            var empty = Snap(
                System.Array.Empty<AudioKeyInfo>(), StageLayoutInfo.Defaults.ToArray(),
                System.Array.Empty<CharacterKeyInfo>(),
                "NullAudioChannel", "NullPortraitChannel", "");

            var merged = ProjectReferenceCaptureStore.MergeForTest(null, empty);

            Assert.That(merged.AudioKeys, Is.Empty);
            Assert.That(merged.Layouts.Select(l => l.Id),
                Is.EqualTo(new[] { "single", "pair", "trio", "quad", "penta" }));
        }

        [Test]
        public void 初回再生時にworld_effectキーの目録をキャプチャする()
        {
            var builder = MakeBuilder();
            builder.RegisterInstance<IWorldEffectSink>(new EnumeratingWorldEffectSink());

            using var container = builder.Build();
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest!;
            Assert.That(snapshot.WorldEffectSinkType, Is.EqualTo(nameof(EnumeratingWorldEffectSink)));
            Assert.That(snapshot.WorldEffectKeys.Single().Key, Is.EqualTo("time_lapse"));
        }

        // 非同期生成の View に依存する登録を模す (生成前は解決すると例外)
        private static ContainerBuilder MakeBuilderWithLatePortrait(System.Func<bool> isReady, System.Action? onResolve = null)
        {
            var builder = MakeBuilder();
            builder.RegisterInstance<IAudioChannel>(new EnumeratingAudioChannel());
            builder.Register<IPortraitChannel>(_ =>
            {
                onResolve?.Invoke();
                return isReady()
                    ? new EnumeratingPortraitChannel()
                    : throw new System.InvalidOperationException("View がまだ生成されていません");
            }, Lifetime.Transient);
            return builder;
        }

        [Test]
        public void Build時にはチャンネルを解決せずキャプチャを予約するだけにする()
        {
            var resolveCount = 0;
            var before = new NovelProjectCapture.Snapshot(
                System.Array.Empty<AudioKeyInfo>(), System.Array.Empty<StageLayoutInfo>(), System.Array.Empty<CharacterKeyInfo>(),
                "", "", "", System.DateTime.Now);
            NovelProjectCapture.Publish(before);

            using var container = MakeBuilderWithLatePortrait(() => true, () => resolveCount++).Build();

            Assert.That(resolveCount, Is.Zero, "Build 時点でチャンネルを解決しない");
            Assert.That(NovelProjectCapture.Latest, Is.SameAs(before), "Build 時点ではキャプチャしない");

            NovelProjectCapture.RunDeferred();

            Assert.That(resolveCount, Is.EqualTo(1));
            Assert.That(NovelProjectCapture.Latest!.Layouts.Single().Id, Is.EqualTo("meeting"));
        }

        [Test]
        public void 予約の実行時に解決できない種別は飛ばし他の種別をキャプチャして警告する()
        {
            using var container = MakeBuilderWithLatePortrait(() => false).Build();

            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning,
                new System.Text.RegularExpressions.Regex("キャプチャに失敗: IPortraitChannel: View がまだ生成されていません"));
            NovelProjectCapture.RunDeferred();

            var snapshot = NovelProjectCapture.Latest!;
            Assert.That(snapshot.AudioChannelType, Is.EqualTo(nameof(EnumeratingAudioChannel)));
            Assert.That(snapshot.Layouts, Is.Empty);
            Assert.That(snapshot.PortraitChannelType, Is.Empty);
        }

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator 初回再生で予約済みのキャプチャを実行する() => UniTask.ToCoroutine(async () =>
        {
            var ran = false;
            NovelProjectCapture.DeferUntilPlayback(() => ran = true);
            using var runner = new NovelScenarioRunner(
                new ScenarioSource(new Novel.View.ResourcesTextAssetLoader()), new VitalRouter.Router(),
                new StubView(), new IdentityTextResolver(), new StubCatalog(),
                preambleSources: new IPreambleSource[] { new PreambleSource(new Novel.View.ResourcesTextAssetLoader()) });

            await runner.PlayAsync("test_variables", CancellationToken.None);

            Assert.That(ran, Is.True);
        });

        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator 初回再生のpreambleロードで糖衣の目録をキャプチャする() => UniTask.ToCoroutine(async () =>
        {
            using var runner = new NovelScenarioRunner(
                new ScenarioSource(new Novel.View.ResourcesTextAssetLoader()), new VitalRouter.Router(),
                new StubView(), new IdentityTextResolver(), new StubCatalog(),
                preambleSources: new IPreambleSource[] { new PreambleSource(new Novel.View.ResourcesTextAssetLoader()) });

            await runner.PlayAsync("test_variables", CancellationToken.None);

            var preamble = NovelProjectCapture.Latest!.Preambles.Single();
            Assert.That(preamble.SourceType, Is.EqualTo(nameof(PreambleSource)));
            Assert.That(preamble.BytecodeHash, Has.Length.EqualTo(40));
            Assert.That(preamble.MethodNames, Does.Contain("say").And.Contain("se_loop").And.Contain("choose"));
            Assert.That(preamble.MethodNames, Does.Not.Contain("cmd"), "呼び出し先 (組込) は定義ではない");
        });

        [Test]
        public void 部分スナップショットのpreambleとworld_effectは往復しモジュール未登録の配線に消されない()
        {
            var full = Snap(
                new[] { new AudioKeyInfo("daily", AudioKeyKind.Bgm) }, System.Array.Empty<StageLayoutInfo>(),
                System.Array.Empty<CharacterKeyInfo>(), "A", "P", "C",
                worldEffectKeys: new[] { new WorldEffectKeyInfo("time_lapse", "時間経過") }, worldEffectSinkType: "CrWorldEffectSink");
            var preambleOnly = new NovelProjectCapture.Snapshot(
                System.Array.Empty<AudioKeyInfo>(), System.Array.Empty<StageLayoutInfo>(), System.Array.Empty<CharacterKeyInfo>(),
                "", "", "", System.DateTime.Now, preambles: new[] { new PreambleInfo("PreambleSource", "abc", new[] { "say" }) });

            var merged = ProjectReferenceCaptureStore.MergeForTest(full, preambleOnly);

            Assert.That(merged.AudioKeys.Single().Key, Is.EqualTo("daily"), "部分スナップショットは他種別を消さない");
            Assert.That(merged.WorldEffectKeys.Single().Note, Is.EqualTo("時間経過"));
            Assert.That(merged.WorldEffectSinkType, Is.EqualTo("CrWorldEffectSink"));
            Assert.That(merged.Preambles.Single().MethodNames.Single(), Is.EqualTo("say"));
        }

        [Test]
        public void 初回再生時に独自コマンドモジュールの語彙をキャプチャする()
        {
            var builder = MakeBuilder();
            builder.RegisterNovelCommand<CustomEchoModule>();

            using var container = builder.Build();
            NovelProjectCapture.RunDeferred();

            var command = NovelProjectCapture.Latest!.Commands.Single();
            Assert.That(command.Name, Is.EqualTo("custom_echo"));
            Assert.That(command.ModuleType, Is.EqualTo(nameof(CustomEchoModule)));
            Assert.That(command.Parameters.Single().Name, Is.EqualTo("text"));
        }

        [Test]
        public void コマンド目録は往復して復元されモジュール未登録の配線に消されない()
        {
            var withCommands = Snap(
                System.Array.Empty<AudioKeyInfo>(), System.Array.Empty<StageLayoutInfo>(), System.Array.Empty<CharacterKeyInfo>(),
                "A", "P", "C", commands: new[]
                {
                    new CommandKeyInfo("location", "LocationCommand", "CrCalendarCommandModule",
                        new[] { new CommandParameterInfo("name", "string", "場所名 (空で消す)") }, "年月日表示の後ろに場所を添える"),
                });
            var withoutModules = Snap(
                new[] { new AudioKeyInfo("battle", AudioKeyKind.Bgm) }, System.Array.Empty<StageLayoutInfo>(),
                System.Array.Empty<CharacterKeyInfo>(), "A2", "P", "C");

            var merged = ProjectReferenceCaptureStore.MergeForTest(withCommands, withoutModules);

            var command = merged.Commands.Single();
            Assert.That(command.Name, Is.EqualTo("location"));
            Assert.That(command.Parameters.Single().TypeName, Is.EqualTo("string"));
            Assert.That(command.Description, Is.EqualTo("年月日表示の後ろに場所を添える"), "説明も往復する");
            Assert.That(command.Parameters.Single().Description, Is.EqualTo("場所名 (空で消す)"));
            Assert.That(merged.AudioKeys.Single().Key, Is.EqualTo("battle"), "非空の種別は置き換わる");
        }

        [Test]
        public void スプライトローダのrootは往復して復元され未キャプチャの配線に消されない()
        {
            // ローダを名乗らない配線 (キャプチャ失敗・別スコープのビルド相当) は root を上書きしない
            var withoutLoader = Snap(
                new[] { new AudioKeyInfo("battle", AudioKeyKind.Bgm) },
                new[] { new StageLayoutInfo("duo_wide", 2) },
                new[] { new CharacterKeyInfo("noise", "ノイズ") },
                "NewAudioChannel", "NewPortraitChannel", "NewCatalog");

            var merged = ProjectReferenceCaptureStore.MergeForTest(RealCapture(), withoutLoader);

            Assert.That(merged.SpriteLoaderType, Is.EqualTo("ResourcesSpriteLoader"));
            Assert.That(merged.SpriteKeyPrefix, Is.EqualTo("Novel/"));
        }

        [Test]
        public void rootを名乗らないローダのプレフィックスはnullのまま保たれる()
        {
            // 空文字 (root 無しが確定) と null (ローダが ISpriteKeyPrefix 未実装で不明) を混同しない
            var unknown = Snap(
                System.Array.Empty<AudioKeyInfo>(), System.Array.Empty<StageLayoutInfo>(),
                System.Array.Empty<CharacterKeyInfo>(),
                "A", "P", "C", "GameSpriteLoader");
            Assert.That(ProjectReferenceCaptureStore.MergeForTest(null, unknown).SpriteKeyPrefix, Is.Null);

            var noRoot = Snap(
                System.Array.Empty<AudioKeyInfo>(), System.Array.Empty<StageLayoutInfo>(),
                System.Array.Empty<CharacterKeyInfo>(),
                "A", "P", "C", "ResourcesSpriteLoader", "");
            Assert.That(ProjectReferenceCaptureStore.MergeForTest(null, noRoot).SpriteKeyPrefix, Is.EqualTo(""));
        }

        // ---- キャプチャ経路 (Publish → ストア)。テスト用シームで一時ファイルへ切り替え、実プロジェクトの
        // Library キャッシュを汚さない ----

        private static readonly string TempCachePath =
            Path.Combine(Path.GetTempPath(), "novelkit-capture-store-test.json");

        [TearDown]
        public void ClearStoreOverrides()
        {
            ProjectReferenceCaptureStore.PlayModeGateForTest = null;
            ProjectReferenceCaptureStore.FilePathForTest = null;
            ProjectReferenceCaptureStore.ResetForTest();
            if (File.Exists(TempCachePath)) File.Delete(TempCachePath);
        }

        private static void UseTempStore(bool playModeGate)
        {
            ProjectReferenceCaptureStore.PlayModeGateForTest = playModeGate;
            ProjectReferenceCaptureStore.FilePathForTest = TempCachePath;
            if (File.Exists(TempCachePath)) File.Delete(TempCachePath);
            ProjectReferenceCaptureStore.ResetForTest();
        }

        [Test]
        public void EditModeのキャプチャはストアに採用されない()
        {
            UseTempStore(playModeGate: false);   // Edit Mode のコンテナビルド相当

            NovelProjectCapture.Publish(RealCapture());

            Assert.That(ProjectReferenceCaptureStore.LoadOrLatest(), Is.Null);
            Assert.That(File.Exists(TempCachePath), Is.False);
        }

        [Test]
        public void PlayMode由来のキャプチャは種別マージで永続化されドメインリロード相当後も残る()
        {
            UseTempStore(playModeGate: true);

            NovelProjectCapture.Publish(RealCapture());
            // novel 未配線スコープのビルド相当 (空キー・空キャラ・標準構図) が後から走っても消えない
            NovelProjectCapture.Publish(Snap(
                System.Array.Empty<AudioKeyInfo>(), StageLayoutInfo.Defaults.ToArray(),
                System.Array.Empty<CharacterKeyInfo>(),
                "NullAudioChannel", "NullPortraitChannel", ""));

            var current = ProjectReferenceCaptureStore.LoadOrLatest();
            Assert.That(current, Is.Not.Null);
            Assert.That(current!.AudioKeys.Single().Key, Is.EqualTo("daily"));
            Assert.That(current.Characters.Single().Id, Is.EqualTo("aria"));
            Assert.That(current.Layouts.Single().Id, Is.EqualTo("meeting"));

            // ドメインリロード相当 (ドメイン内キャッシュ破棄) 後もディスクから復元される
            ProjectReferenceCaptureStore.ResetForTest();
            var reloaded = ProjectReferenceCaptureStore.LoadOrLatest();
            Assert.That(reloaded, Is.Not.Null);
            Assert.That(reloaded!.AudioKeys.Single().Key, Is.EqualTo("daily"));
            Assert.That(reloaded.Characters.Single().Id, Is.EqualTo("aria"));
        }

        [Test]
        public void アセット参照はGUID永続化を往復してアセット実体へ復元される()
        {
            // 往復の検証にはその場で作る一時アセットを使う。FindAssets の名前検索は
            // 取り込み直後 (CI の新規チェックアウト等) は検索インデックスが未完成で
            // パッケージ内アセットを返さないことがあり、テストが環境依存で落ちるため
            var asset = UnityEngine.ScriptableObject.CreateInstance<GuidRoundTripProbeAsset>();
            const string path = "Assets/__GuidRoundTripProbe.asset";
            try
            {
                UnityEditor.AssetDatabase.CreateAsset(asset, path);

                var captured = Snap(
                    new[] { new AudioKeyInfo("daily", AudioKeyKind.Bgm, null, asset) },
                    System.Array.Empty<StageLayoutInfo>(), System.Array.Empty<CharacterKeyInfo>(),
                    "GameAudioChannel", "GamePortraitChannel", "");

                var restored = ProjectReferenceCaptureStore.MergeForTest(null, captured);

                Assert.That(restored.AudioKeys.Single().Asset, Is.SameAs(asset));
            }
            finally
            {
                UnityEditor.AssetDatabase.DeleteAsset(path);
            }
        }
    }

    // GUID 往復テスト専用の一時アセット型 (CreateAsset できるよう名前空間スコープに置く)
    internal sealed class GuidRoundTripProbeAsset : UnityEngine.ScriptableObject
    {
    }
}
