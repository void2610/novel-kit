#nullable enable
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Novel.Assets
{
    // 実装は View でも Presenter でもよいため "View" ではなく Channel と呼ぶ (IAudioChannel と同じ位置づけ)

    // slot 割り当ても同一立ち絵の出し直しの抑止も IPortraitDirector が持つため、実装は出すだけでよい
    public interface IPortraitChannel
    {
        // 既存キャラの移動/退場アニメは実装側が差分検出で決める
        UniTask SwitchLayoutAsync(PortraitLayout layout, CancellationToken ct);

        /// <summary>
        /// 指定 slot に立ち絵を出す。誰の絵かは渡さない (表示先は slot で決まるため)。
        /// キャラ別に入退場演出を出し分けたい場合は、stage 宣言を写して game 側で slot → character を持つ
        /// </summary>
        UniTask ShowAsync(int slotIndex, ResolvedSprite portrait, CancellationToken ct);

        UniTask HideAsync(int slotIndex, CancellationToken ct);

        // 全 slot の立ち絵をフェードを待たずに消す (ロードなどで画面を白紙へ戻すとき)
        void HideAllImmediate();

        /// <summary>
        /// slot を移るキャラの立ち絵を、消して出し直さずに新しい slot へ動かせるか。
        /// true の実装には、stage 切替での slot の移動を <see cref="SwitchLayoutAsync(PortraitLayout, IReadOnlyDictionary{int, int}, CancellationToken)"/> でまとめて渡す
        /// </summary>
        bool MovesBetweenSlots => false;

        /// <summary><see cref="SwitchLayoutAsync(PortraitLayout, IReadOnlyDictionary{int, int}, CancellationToken)"/> の moves で、その slot のキャラが退場することを表す移動先</summary>
        const int EXIT_SLOT = -1;

        /// <summary>
        /// 構図を切り替え、moves (旧 slot → 新 slot) の立ち絵を新しい slot へ動かす。<see cref="MovesBetweenSlots"/> が true の実装だけに呼ばれる。
        /// 移動先が <see cref="EXIT_SLOT"/> の slot は退場で、移動と同時に消す (Director はこの退場に HideAsync を呼ばない)
        /// </summary>
        UniTask SwitchLayoutAsync(PortraitLayout layout, IReadOnlyDictionary<int, int> moves, CancellationToken ct) => SwitchLayoutAsync(layout, ct);

        /// <summary>
        /// この実装が扱える構図の目録 (project-reference ADR)。エディタのプロジェクトリファレンスが
        /// 初回再生時のキャプチャが読む。既定は標準 5 構図 (single〜penta)。独自構図を持つ実装はオーバーライドして返す
        /// (キーの列挙のみで、副作用や重い処理を伴わないこと)。
        /// </summary>
        IEnumerable<StageLayoutInfo> EnumerateLayouts() => StageLayoutInfo.Defaults;
    }

    /// <summary>背景 (全画面・場面)。</summary>
    public interface IBackgroundChannel
    {
        UniTask ShowAsync(ResolvedSprite background, CancellationToken ct);
    }

    /// <summary>イベント CG (全画面の一枚絵)。背景とはレイヤーも game 側の関心も別なので口を分ける。</summary>
    public interface IStillChannel
    {
        UniTask ShowAsync(ResolvedSprite still, CancellationToken ct);
    }

    /// <summary>補足画像を画面中央に表示する (立ち絵と同層想定。全画面 CG の IStillChannel とは別レイヤー)。</summary>
    public interface ICenterImageChannel
    {
        UniTask ShowAsync(ResolvedSprite image, CancellationToken ct);
        UniTask HideAsync(CancellationToken ct);
    }
}
