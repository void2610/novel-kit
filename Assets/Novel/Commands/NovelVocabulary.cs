#nullable enable
using MRubyCS.Serializer;
using VitalRouter;

namespace Novel.Commands
{
    // リッチ統一語彙。未配線コマンドはハンドラ側で no-op（dsl-vocabulary）。引数詳細は実装段階の暫定

    // 選択肢提示 → 選んだ index を StateKey に書き戻し、Ruby は state[:key] で分岐する
    [MRubyObject]
    public readonly partial record struct ChooseCommand : ICommand
    {
        public string[] Options { get; init; }
        public string StateKey { get; init; }
    }

    // フラグ/変数設定（単一 int 名前空間）
    [MRubyObject]
    public readonly partial record struct FlagCommand : ICommand
    {
        public string Key { get; init; }
        public int Value { get; init; }
    }

    // 立ち絵: stage 宣言で割り当てられたスロットに 1 枚差し替える。 slot 位置は IPortraitDirector が解決する。
    [MRubyObject]
    public readonly partial record struct PortraitCommand : ICommand
    {
        public string Character { get; init; }
        public string PortraitKey { get; init; }
    }

    // 場面 (cast) を宣言。 LayoutId + 配列順の cast で「キャラ → slot index (0..N-1)」を一括設定する。
    // 配列を渡す形 (stage :trio, [:a, :b, :c]) と hash を渡す形 (stage :trio, a: 0, b: 2, c: 1) は preamble で吸収。
    // ここではフラット配列で受け取り、 偶数 index に Character、 奇数 index に SlotIndex の文字列を並べる
    // (MRuby と C# の橋渡しでヘテロ配列より安定するため)。
    [MRubyObject]
    public readonly partial record struct StageCommand : ICommand
    {
        public string LayoutId { get; init; }
        // 例: ["taylor", "0", "kii", "1", "protagonist", "2"]
        public string[] CastPairs { get; init; }
    }

    // 指定キャラを場面から退場 (cast から外し、 該当 slot を非表示に)
    [MRubyObject]
    public readonly partial record struct ExitCommand : ICommand
    {
        public string Character { get; init; }
    }

    // すべての cast をクリアして場面をリセット
    [MRubyObject]
    public readonly partial record struct ClearStageCommand : ICommand
    {
    }

    // 背景差し替え
    [MRubyObject]
    public readonly partial record struct BackgroundCommand : ICommand
    {
        public string BackgroundKey { get; init; }
    }

    // イベント CG（一枚絵）
    [MRubyObject]
    public readonly partial record struct StillCommand : ICommand
    {
        public string StillKey { get; init; }
    }

    // 補足画像を画面中央に表示（立ち絵と同層。空キーは無効）
    [MRubyObject]
    public readonly partial record struct CenterImageCommand : ICommand
    {
        public string ImageKey { get; init; }
    }

    // 中央の補足画像を消す
    [MRubyObject]
    public readonly partial record struct HideCenterImageCommand : ICommand
    {
    }

    // 効果音
    [MRubyObject]
    public readonly partial record struct SeCommand : ICommand
    {
        public string SeKey { get; init; }

        // 鳴り終わるまで次へ進まない (音を聞かせてから台詞へ移る場面用)
        public bool Wait { get; init; }

        // 音量倍率 (実装側の登録音量への倍率)。0 以下は既定の 1 倍として扱う
        public float Volume { get; init; }

        // フェードアウトを除いて鳴らす長さ (秒)。0 はクリップ全長。待たずに次へ進む
        public float Seconds { get; init; }

        // Seconds の後に続くフェードアウトの長さ (秒)。0 はフェードアウトなし (Seconds が全長より短ければその場で止める)
        public float FadeOut { get; init; }

        // 鳴らし始めのフェードインの長さ (秒)。0 はフェードインなし。Seconds の頭に含む
        public float FadeIn { get; init; }
    }

    // 効果音の繰り返し再生（interval 秒間隔で count 回。blocking 性は sink の実装が決める）
    [MRubyObject]
    public readonly partial record struct SeLoopCommand : ICommand
    {
        public string SeKey { get; init; }
        public float Interval { get; init; }
        public int Count { get; init; }
    }

    // BGM（空文字 = 停止）
    [MRubyObject]
    public readonly partial record struct BgmCommand : ICommand
    {
        public string BgmKey { get; init; }
    }

    // 明示待機（秒）
    [MRubyObject]
    public readonly partial record struct WaitCommand : ICommand
    {
        public float Seconds { get; init; }
    }

    // 世界エフェクト（カメラ/画面/gameplay への脱出）。blocking 性は game の sink が返すタスクで決まる（effect-await）
    [MRubyObject]
    public readonly partial record struct WorldEffectCommand : ICommand
    {
        public string EffectKey { get; init; }
        public float[] Args { get; init; }
        // 色を持つ効果 (fade 等) 向けの任意指定。HTML 色名か #rrggbb。未指定は sink の既定色
        public string? Color { get; init; }
    }

    // テキストウィンドウの表示 / 非表示切替 (イベント CG 表示時に一時的に隠す等)
    [MRubyObject]
    public readonly partial record struct MessageWindowVisibilityCommand : ICommand
    {
        public bool Visible { get; init; }
    }

    // 表示中のセリフ・話者名の消去 (ウィンドウは出したまま。場面転換で直前のセリフを残さない用途)
    [MRubyObject]
    public readonly partial record struct ClearMessageCommand : ICommand;
}
