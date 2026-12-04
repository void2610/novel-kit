#nullable enable
namespace Novel.Runtime
{
    /// <summary>
    /// プレイヤーがスキップ中かを読む口。スキップの状態は game の View が持つため game が供給する (未供給なら常に false)。
    /// スキップ中は本文だけでなく演出 (wait / se / world_effect / cinematic / 立ち絵等のフェード) も待たずに終わった状態にする
    /// </summary>
    public interface INovelSkipSource
    {
        bool IsSkipping { get; }
    }

    public sealed class NullNovelSkipSource : INovelSkipSource
    {
        public bool IsSkipping => false;
    }
}
