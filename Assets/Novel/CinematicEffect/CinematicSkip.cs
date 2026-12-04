#nullable enable
using System.Threading;
using Cysharp.Threading.Tasks;
using Void2610.CinematicEffect;

namespace Novel.Cinematic
{
    /// <summary>スキップ中の演出の流し方。待つ段を落とし、終わった後も残る演出の開始と停止だけを待たずに流す</summary>
    public static class CinematicSkip
    {
        /// <summary>
        /// 一度きりの演出 (PlayAndAwait) と間 (Delay) を落とした列を待たずに流す。
        /// 残る演出 (Play) と止める演出 (Stop) は流すので、スキップを抜けた先の画面は最後まで再生したときと揃う
        /// </summary>
        public static void RunSkipped(this CinematicEffectDirector director, CinematicSequence sequence, CancellationToken ct)
            => director.RunAsync(sequence.WithoutWaits(), ct).Forget();
    }
}
