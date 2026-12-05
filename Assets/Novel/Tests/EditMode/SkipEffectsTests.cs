#nullable enable
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Novel.Assets;
using Novel.Commands;
using Novel.Runtime;
using UnityEngine;
using UnityEngine.TestTools;

namespace Novel.Tests
{
    // スキップ中は演出 (wait / se) を待たずに次へ進むことを固定する
    public class SkipEffectsTests
    {
        private sealed class SkipSource : INovelSkipSource
        {
            public bool IsSkipping { get; set; }
        }

        private sealed class RecordingAudioChannel : IAudioChannel
        {
            public readonly List<string> Played = new();
            public UniTask PlaySeAsync(string seKey, CancellationToken ct)
            {
                Played.Add(seKey);
                return UniTask.CompletedTask;
            }
            public UniTask PlaySeLoopAsync(string seKey, float interval, int count, CancellationToken ct)
            {
                Played.Add(seKey);
                return UniTask.CompletedTask;
            }
            public void PlayBgm(string bgmKey) { }
            public void StopBgm() { }
            public IEnumerable<AudioKeyInfo> EnumerateKeys() => System.Array.Empty<AudioKeyInfo>();
        }

        private sealed class StubView : INovelView
        {
            public UniTask ShowMessageAsync(NovelLine line, CancellationToken ct) => UniTask.CompletedTask;
            public UniTask<int> ShowChoicesAsync(IReadOnlyList<string> options, CancellationToken ct) => UniTask.FromResult(0);
            public void SetMessageWindowVisible(bool visible) { }
            public void ClearMessage() { }
        }

        private sealed class StubStateStore : IStateStore
        {
            private readonly Dictionary<string, int> _values = new();
            private readonly HashSet<string> _read = new();

            public int Get(string key) => _values.TryGetValue(key, out var v) ? v : 0;
            public void Set(string key, int value) => _values[key] = value;
            public void Unset(string key) => _values.Remove(key);
            public bool Has(string key) => _values.ContainsKey(key);
            public bool IsRead(string textId) => _read.Contains(textId);
            public void MarkRead(string textId) => _read.Add(textId);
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

        private static NovelCommandHandler MakeHandler(SkipSource skip, IAudioChannel? audio = null) =>
            new(new StubView(), new StubStateStore(), new IdentityTextResolver(), new StubCatalog(),
                audio: audio, progress: new NovelPlaybackProgress(skip));

        [UnityTest]
        public IEnumerator スキップ中のwaitは待たない() => UniTask.ToCoroutine(async () =>
        {
            var handler = MakeHandler(new SkipSource { IsSkipping = true });
            var startedAt = Time.realtimeSinceStartup;

            await handler.On(new WaitCommand { Seconds = 10f }, CancellationToken.None);

            Assert.That(Time.realtimeSinceStartup - startedAt, Is.LessThan(1f));
        });

        [UnityTest]
        public IEnumerator 待っている途中でスキップに入るとwaitを切り上げる() => UniTask.ToCoroutine(async () =>
        {
            var skip = new SkipSource();
            var wait = MakeHandler(skip).On(new WaitCommand { Seconds = 10f }, CancellationToken.None);
            await UniTask.DelayFrame(2);
            Assert.That(wait.Status, Is.EqualTo(UniTaskStatus.Pending), "スキップ前は待つ");

            skip.IsSkipping = true;
            var startedAt = Time.realtimeSinceStartup;
            await wait;

            Assert.That(Time.realtimeSinceStartup - startedAt, Is.LessThan(1f));
        });

        [Test]
        public void スキップ中は効果音を鳴らさない()
        {
            var audio = new RecordingAudioChannel();
            var handler = MakeHandler(new SkipSource { IsSkipping = true }, audio);

            handler.On(new SeCommand { SeKey = "bell", Wait = true }, CancellationToken.None).GetAwaiter().GetResult();
            handler.On(new SeLoopCommand { SeKey = "step", Interval = 1f, Count = 3 }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.Empty);
        }

        [Test]
        public void スキップしていなければ効果音を鳴らす()
        {
            var audio = new RecordingAudioChannel();

            MakeHandler(new SkipSource(), audio).On(new SeCommand { SeKey = "bell" }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { "bell" }));
        }
    }
}
