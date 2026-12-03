#nullable enable
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Novel.Runtime
{
    /// <summary>
    /// se の再生指定 (audio-scope で「実装時に詰める」とした引数の確定形)。
    /// Seconds はフェードアウトを除いて鳴らす長さで、指定した場合は再生はその長さまでは完了しない。
    /// FadeOut はその後に続くフェードアウトの長さで、WaitUntilEnd が true ならフェードアウトの終わりまで待つ。
    /// Seconds も WaitUntilEnd も無い FadeOut だけの指定では再生は即完了し、フェードアウトは
    /// クリップの終わりに合わせて再生側で掛かり続ける (待ちはシナリオ側の wait で書く)。
    /// </summary>
    public readonly struct SePlayOptions : System.IEquatable<SePlayOptions>
    {
        public string SeKey { get; }
        public bool WaitUntilEnd { get; }

        /// <summary>音量倍率 (実装側の登録音量への倍率)。1 が既定</summary>
        public float Volume { get; }

        /// <summary>フェードアウトを除いて鳴らす長さ (秒)。0 はクリップ全長</summary>
        public float Seconds { get; }

        /// <summary>フェードアウトの長さ (秒)。0 はフェードアウトなし</summary>
        public float FadeOut { get; }

        public SePlayOptions(string seKey, bool waitUntilEnd = false, float volume = 1f, float seconds = 0f, float fadeOut = 0f)
        {
            SeKey = seKey;
            WaitUntilEnd = waitUntilEnd;
            Volume = volume;
            Seconds = seconds;
            FadeOut = fadeOut;
        }

        public bool Equals(SePlayOptions other) =>
            SeKey == other.SeKey && WaitUntilEnd == other.WaitUntilEnd && Volume == other.Volume && Seconds == other.Seconds && FadeOut == other.FadeOut;

        public override bool Equals(object? obj) => obj is SePlayOptions other && Equals(other);

        public override int GetHashCode() => System.HashCode.Combine(SeKey, WaitUntilEnd, Volume, Seconds, FadeOut);
    }

    // se/bgm
    // (スプライトを扱う立ち絵/背景/中央画像のファセットは Novel.Assets 側にある)
    public interface IAudioChannel
    {
        UniTask PlaySeAsync(string seKey, CancellationToken ct);

        /// <summary>waitUntilEnd が true なら鳴り終わるまで待つ。待てない実装は既定で鳴らすだけにする</summary>
        UniTask PlaySeAsync(string seKey, bool waitUntilEnd, CancellationToken ct) => PlaySeAsync(seKey, ct);

        /// <summary>
        /// 音量・長さ・フェードアウト付きで鳴らす。対応しない実装は既定で通常の再生 (キーと待つ指定だけ) に落とすため、
        /// 既存の実装はこの口を実装しなくても従来どおり動く
        /// </summary>
        UniTask PlaySeAsync(SePlayOptions options, CancellationToken ct) => PlaySeAsync(options.SeKey, options.WaitUntilEnd, ct);

        /// <summary>SE のクリップ長 (秒)。長さを返せない実装は既定の 0 (不明) でよい。auto で鳴らし終えるまで待つ挙動に使う</summary>
        float GetSeLength(string seKey) => 0f;
        UniTask PlaySeLoopAsync(string seKey, float interval, int count, CancellationToken ct);
        void PlayBgm(string bgmKey);
        void StopBgm();

        /// <summary>
        /// この実装が解決できる音キーの目録 (project-reference ADR)。エディタのプロジェクトリファレンスが
        /// 初回再生時のキャプチャが読む。キーの列挙のみで、実アセットのロード等の重い処理を伴わないこと。
        /// 既定実装は置かない — 実装忘れが「再生しても音キーが出ない」という沈黙の空目録になるため、
        /// 明示実装をコンパイルエラーで要求する。一覧を持てない実装は空を明示的に返す。
        /// 既に保持している AudioClip 参照を <see cref="AudioKeyInfo.Asset"/> に渡すと (任意)、
        /// プロジェクトリファレンスの試聴がキー体系に依存せず効く。
        /// </summary>
        IEnumerable<AudioKeyInfo> EnumerateKeys();
    }
}
