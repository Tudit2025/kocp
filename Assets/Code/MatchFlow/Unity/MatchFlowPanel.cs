using System.Collections.Generic;
using UnityEngine;

namespace Kocp.MatchFlow.Unity
{
    /// <summary>Minimal frontend/results view; all transitions and ranking come from the flow owners.</summary>
    public sealed class MatchFlowPanel : MonoBehaviour, IMatchFlowObserver
    {
        public MatchFlowHost Host;
        MatchSnapshot snapshot;
        public void Present(MatchSnapshot value, IReadOnlyList<FlowEvent> events) => snapshot = value;
        public void Clear() => snapshot = null;
        void OnGUI()
        {
            if (!Host || Application.isBatchMode) return;
            GUILayout.BeginArea(new Rect(12, 90, 340, 340), GUI.skin.box);
            var phase = Host.ApplicationFlow.Phase;
            if (phase == ApplicationPhase.Frontend)
            {
                GUILayout.Label("对局准备");
                if (!string.IsNullOrEmpty(Host.Error)) GUILayout.Label(Host.Error);
                if (GUILayout.Button("开始对局")) Host.BeginConfigured();
            }
            else if (phase == ApplicationPhase.Loading)
            {
                GUILayout.Label("等待角色就绪…");
                if (GUILayout.Button("取消")) Host.Leave();
            }
            else if (snapshot != null)
            {
                GUILayout.Label(phase == ApplicationPhase.Results ? "对局结算" : "对局进行中");
                GUILayout.Label($"剩余 {snapshot.RemainingMilliseconds / 1000}s · 缩圈 {snapshot.RingOrder}");
                GUILayout.Label(snapshot.Boss == BossPhase.Locked ? "首领点未解锁" : snapshot.Boss == BossPhase.Active ? "首领争夺" : "人数占点");
                foreach (var squad in snapshot.Squads)
                    GUILayout.Label($"{squad.Rank}. 小队 {squad.SquadId}   {squad.Score.ToString("F" + Host.Session.Rules.ScoreDigits)} 分");
                if (GUILayout.Button("退出本局")) Host.Leave();
            }
            GUILayout.EndArea();
        }
    }
}
