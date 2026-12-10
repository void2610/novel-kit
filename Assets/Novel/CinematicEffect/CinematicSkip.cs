#nullable enable
using System.Threading;
using Cysharp.Threading.Tasks;
using Void2610.CinematicEffect;

namespace Novel.Cinematic
{
    /// <summary>スキップ中の演出の流し方。待つ段を落とし、終わった後も残る演出の開始と停止だけを即座に済ませる</summary>
    public static class CinematicSkip
    {
        /// <summary>
        /// 一度きりの演出 (PlayAndAwait) と間 (Delay) を落とした列を待たずに流す。
        /// 残る演出 (Play) と止める演出 (Stop) は掛かり始めと解けの時間を 0 にして流すので、スキップを抜けた直後の画面から最後まで再生したときと揃う
        /// </summary>
        public static void RunSkipped(this CinematicEffectDirector director, CinematicSequence sequence, CancellationToken ct)
            => director.RunAsync(sequence.WithoutWaits(), ct).Forget();
    }
}
