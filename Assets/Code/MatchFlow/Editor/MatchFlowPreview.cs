using System;
using System.Linq;
using Kocp.MatchFlow.Unity;
using UnityEditor;
using UnityEngine;

namespace Kocp.MatchFlow.Editor
{
    /// <summary>Explicit rule simulation, not fake combat/AI or an automatically installed production match.</summary>
    public sealed class MatchFlowPreview : EditorWindow
    {
        MatchSession session;
        int selectedParticipant = 1;
        string error;
        [MenuItem("Tools/KOCP/Match Flow/Flow Simulation")]
        static void Open() => GetWindow<MatchFlowPreview>("Flow simulation");
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Rule simulation with a complete synthetic roster. Scene combat, resource settlement and insertion are separate integrations.", MessageType.Info);
            if (GUILayout.Button("New session from current exported rules"))
            {
                try
                {
                    var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Game/MatchFlow/Rules.json");
                    if (!asset) throw new InvalidOperationException("Run Tools/MatchFlow/export_rules.py first.");
                    var rules = MatchRuleDocument.Parse(asset.text).CreateRules();
                    var roster = Enumerable.Range(1, rules.MinimumSquads * rules.SquadSize)
                        .Select(id => new ParticipantRegistration(id, (id - 1) / rules.SquadSize + 1)).ToArray();
                    session?.Dispose(); session = new MatchSession(Guid.NewGuid().ToString("N"), rules, roster);
                    foreach (var member in roster) session.SetReady(member.Id, true);
                    session.Start(); selectedParticipant = 1; error = null;
                }
                catch (Exception exception) { error = exception.Message; }
            }
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
            if (session == null) return;
            var state = session.Snapshot;
            EditorGUILayout.LabelField($"{state.Phase} | {state.ElapsedMilliseconds / 1000m}s | ring {state.RingOrder} | Boss {state.Boss}");
            EditorGUILayout.BeginHorizontal();
            foreach (int seconds in new[] { 1, 25, 120 })
                if (GUILayout.Button("+" + seconds + "s")) session.AdvanceTo(session.ElapsedMilliseconds + seconds * 1000L);
            EditorGUILayout.EndHorizontal();
            selectedParticipant = EditorGUILayout.IntSlider("Participant", selectedParticipant, 1, state.Participants.Count);
            if (session.TryGetParticipant(selectedParticipant, out var player))
            {
                EditorGUILayout.LabelField($"Life {player.Life.Generation}: {player.Phase} | {player.Capabilities} | budget {player.Budget}");
                bool next = EditorGUILayout.Toggle("Inside scoring zone", player.InScoringZone);
                if (next != player.InScoringZone) session.SetPresence(player.Life, next, true);
                if (GUILayout.Button("Report death")) session.ReportDeath(player.Life);
                if (GUILayout.Button("Acknowledge completed resource settlement")) session.CompleteDeathSettlement(player.Life);
                if (GUILayout.Button("Validated landing point: begin insertion")) session.BeginInsertion(player.Life, out _);
                if (GUILayout.Button("Acknowledge landed actor")) session.ConfirmLanded(player.Life);
                if (GUILayout.Button("Report Boss defeated by selected participant")) session.ReportBossDefeated(player.Life.ParticipantId);
            }
            foreach (var squad in state.Squads) EditorGUILayout.LabelField($"#{squad.Rank} Squad {squad.SquadId}: {squad.Score} points, {squad.OccupancyMilliseconds / 1000m} person-seconds");
            session.DrainEvents();
        }
        void OnDisable() { session?.Dispose(); session = null; }
    }
}
