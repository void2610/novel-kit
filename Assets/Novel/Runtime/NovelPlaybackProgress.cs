#nullable enable
using System;

namespace Novel.Runtime
{
    // say 通し番号と早送り状態を runner とハンドラで共有する (セリフ単位セーブのカーソルの源)
    public sealed class NovelPlaybackProgress
    {
        // 再生中のシナリオキー (未再生なら空)。独自コマンドモジュールが診断に添える位置情報
        public string ScenarioKey { get; private set; } = "";

        // 現在の再生（PlayAsync 1 回）内で処理を開始した say の通し番号（1 始まり。0 = 未開始）
        public int SayNumber { get; private set; }

        // 直近に処理した say の原文 (タグ込み・未 resolve)。エラー時に .rb を検索して位置を特定するための手掛かりで、
        // 訳文や変数展開後だと .rb の記述と一致しないため原文のまま持つ
        public string LastSayText { get; private set; } = "";

        // 早送り中か。say 以外のコマンド（wait / se / world_effect 等）が演出スキップの判定に使う
        public bool IsFastForwarding => _fastForwardTarget > 0;

        // プレイヤーがスキップ中か。演出を待たずに終わった状態にする判定に使う (早送りと違い、続いている演出は残す)
        public bool IsSkipping => _skipSource.IsSkipping;

        // 早送りが目標の say に届いた瞬間に発火する。早送り中に飛ばした演出のうち、続いているものを復帰地点で再現する契機
        public event Action? FastForwardReached;

        // 通常表示へ戻す say 番号。0 = 早送りなし
        private int _fastForwardTarget;

        private readonly INovelSkipSource _skipSource;

        public NovelPlaybackProgress(INovelSkipSource? skipSource = null)
        {
            _skipSource = skipSource ?? new NullNovelSkipSource();
        }

        internal void Reset(string scenarioKey, int fastForwardTarget)
        {
            ScenarioKey = scenarioKey;
            SayNumber = 0;
            LastSayText = "";
            _fastForwardTarget = fastForwardTarget;
        }

        // 戻り値: この say を表示スキップすべきか。目標到達の say 自身は通常表示に戻す (プレイヤーが保存した行を再表示するため)
        internal bool AdvanceSay(string text)
        {
            SayNumber++;
            LastSayText = text;
            if (_fastForwardTarget <= 0) return false;
            if (SayNumber >= _fastForwardTarget)
            {
                _fastForwardTarget = 0;
                FastForwardReached?.Invoke();
                return false;
            }
            return true;
        }
    }
}
