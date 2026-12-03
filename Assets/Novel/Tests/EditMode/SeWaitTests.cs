#nullable enable
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Novel.Assets;
using Novel.Commands;
using Novel.Runtime;

namespace Novel.Tests
{
    // se の wait 指定が音の実装まで届き、待つかどうかを実装が決められることを固定する
    public class SeWaitTests
    {
        private sealed class RecordingAudioChannel : IAudioChannel
        {
            public readonly List<(string Key, bool Wait)> Played = new();
            public UniTask PlaySeAsync(string seKey, CancellationToken ct) => PlaySeAsync(seKey, false, ct);
            public UniTask PlaySeAsync(string seKey, bool waitUntilEnd, CancellationToken ct)
            {
                Played.Add((seKey, waitUntilEnd));
                return UniTask.CompletedTask;
            }
            public UniTask PlaySeLoopAsync(string seKey, float interval, int count, CancellationToken ct) => UniTask.CompletedTask;
            public void PlayBgm(string bgmKey) { }
            public void StopBgm() { }
            public IEnumerable<AudioKeyInfo> EnumerateKeys() => System.Array.Empty<AudioKeyInfo>();
        }

        // 音量・長さ・フェードアウトの指定を受ける実装
        private sealed class OptionsAudioChannel : IAudioChannel
        {
            public readonly List<SePlayOptions> Played = new();
            public readonly List<string> PlayedPlain = new();
            public UniTask PlaySeAsync(string seKey, CancellationToken ct)
            {
                PlayedPlain.Add(seKey);
                return UniTask.CompletedTask;
            }
            public UniTask PlaySeAsync(SePlayOptions options, CancellationToken ct)
            {
                Played.Add(options);
                return UniTask.CompletedTask;
            }
            public UniTask PlaySeLoopAsync(string seKey, float interval, int count, CancellationToken ct) => UniTask.CompletedTask;
            public void PlayBgm(string bgmKey) { }
            public void StopBgm() { }
            public IEnumerable<AudioKeyInfo> EnumerateKeys() => System.Array.Empty<AudioKeyInfo>();
        }

        // 待つ指定の無い既存実装 (PlaySeAsync(key, ct) だけを持つ) も、そのまま鳴らせる
        private sealed class LegacyAudioChannel : IAudioChannel
        {
            public readonly List<string> Played = new();
            public UniTask PlaySeAsync(string seKey, CancellationToken ct)
            {
                Played.Add(seKey);
                return UniTask.CompletedTask;
            }
            public UniTask PlaySeLoopAsync(string seKey, float interval, int count, CancellationToken ct) => UniTask.CompletedTask;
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

        private static NovelCommandHandler MakeHandler(IAudioChannel audio) =>
            new(new StubView(), new StubStateStore(), new IdentityTextResolver(), new StubCatalog(), audio: audio);

        [Test]
        public void wait指定が音の実装に渡る()
        {
            var audio = new RecordingAudioChannel();
            var handler = MakeHandler(audio);

            handler.On(new SeCommand { SeKey = "bell", Wait = true }, CancellationToken.None).GetAwaiter().GetResult();
            handler.On(new SeCommand { SeKey = "door" }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { ("bell", true), ("door", false) }));
        }

        [Test]
        public void 待つ指定を持たない実装でも鳴る()
        {
            var audio = new LegacyAudioChannel();

            MakeHandler(audio).On(new SeCommand { SeKey = "bell", Wait = true }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { "bell" }));
        }

        [Test]
        public void 音量と長さとフェードアウトの指定が音の実装に渡る()
        {
            var audio = new OptionsAudioChannel();

            MakeHandler(audio).On(new SeCommand { SeKey = "cook", Volume = 2f, Seconds = 4f, FadeOut = 1f }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { new SePlayOptions("cook", volume: 2f, seconds: 4f, fadeOut: 1f) }));
            Assert.That(audio.PlayedPlain, Is.Empty);
        }

        [Test]
        public void フェードインの指定が音の実装に渡る()
        {
            var audio = new OptionsAudioChannel();

            MakeHandler(audio).On(new SeCommand { SeKey = "park", Volume = 0.25f, Seconds = 4f, FadeIn = 1f, FadeOut = 1f }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { new SePlayOptions("park", volume: 0.25f, seconds: 4f, fadeOut: 1f, fadeIn: 1f) }));
            Assert.That(audio.PlayedPlain, Is.Empty);
        }

        [Test]
        public void フェードインだけの指定でも指定付きの口で鳴る()
        {
            var audio = new OptionsAudioChannel();

            MakeHandler(audio).On(new SeCommand { SeKey = "park", Volume = 1f, FadeIn = 0.5f }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { new SePlayOptions("park", fadeIn: 0.5f) }));
            Assert.That(audio.PlayedPlain, Is.Empty);
        }

        [Test]
        public void 鳴らし方の指定のないseは従来の口で鳴る()
        {
            var audio = new OptionsAudioChannel();

            MakeHandler(audio).On(new SeCommand { SeKey = "bell", Volume = 1f }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.Empty);
            Assert.That(audio.PlayedPlain, Is.EqualTo(new[] { "bell" }));
        }

        [Test]
        public void 追加の指定を持たない実装では追加の指定は落ちて従来どおり鳴る()
        {
            var audio = new RecordingAudioChannel();

            MakeHandler(audio).On(new SeCommand { SeKey = "cook", Volume = 2f, Seconds = 4f, FadeOut = 1f }, CancellationToken.None).GetAwaiter().GetResult();

            Assert.That(audio.Played, Is.EqualTo(new[] { ("cook", false) }));
        }
    }
}
