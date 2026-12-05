#nullable enable
namespace Novel.Cinematic
{
    /// <summary>
    /// 標準 world_effect (<see cref="BuiltinTransitionWorldEffectSink.TryBuild"/>) の尺の既定。
    /// 演出の手触りは game ごとに違うため、自前 sink から委譲するときに差し替えて渡す
    /// </summary>
    /// <param name="ShakeDuration">shake の強さ 1 での揺れの秒数 (強さが 1 を超えた分だけ 0.1 秒ずつ延びる)</param>
    public sealed record BuiltinWorldEffectSettings(float ShakeDuration = 0.5f)
    {
        public static readonly BuiltinWorldEffectSettings Default = new();
    }
}
