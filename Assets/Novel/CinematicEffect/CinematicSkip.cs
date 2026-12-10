#nullable enable
using System.Threading;
using Cysharp.Threading.Tasks;
using Novel.Runtime;
using Void2610.CinematicEffect;

namespace Novel.Cinematic
{
    /// <summary>飛ばし中かどうかで演出の流し方を選ぶ。演出を流す受け口はこれを通し、飛ばし中の分岐を自前で書かない</summary>
    public static class CinematicSkip
    {
        /// <summary>
        /// 通常は最後まで再生して待つ。飛ばし中は一度きりの演出 (PlayAndAwait) と間 (Delay) を落とし、
        /// 残る演出 (Play) と止める演出 (Stop) は掛かり始めと解けの時間を 0 にして待たずに流すので、抜けた直後の画面から最後まで再生したときと揃う
        /// </summary>
        public static UniTask RunAsync(this CinematicEffectDirector director, CinematicSequence sequence, NovelPlaybackProgress progress, CancellationToken ct)
        {
            if (!progress.IsSkipping) return director.RunAsync(sequence, ct);
            director.RunAsync(sequence.WithoutWaits(), ct).Forget();
            return UniTask.CompletedTask;
        }
    }
}
