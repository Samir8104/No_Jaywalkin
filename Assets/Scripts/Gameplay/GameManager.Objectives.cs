using UnityEngine;

namespace NoJaywalking
{
    public sealed partial class GameManager
    {
        private readonly float[] _cooldowns = new float[4]; // The cooldowns for every payphone

        public bool ObjectivesUnlocked => Frame.phase == MatchPhase.Playing &&
            Frame.roundDuration - Frame.secondsLeft >= MatchRules.ObjectiveWarmup;

        public float ObjectiveCooldown(int index) => index switch
        { 0 => Frame.objective0, 1 => Frame.objective1, 2 => Frame.objective2, 3 => Frame.objective3, _ => 0 };

        public int NearestObjective(Vector3 position)
        {
            var result = -1;
            var distance = 2.8f;
            for (var i = 0; i < objectives.Length; i++)
            {
                var candidate = Vector3.Distance(position + Vector3.up, objectives[i].position + Vector3.up);
                if (candidate < distance)
                {
                    result = i;
                    distance = candidate;
                }
            }
            return result;
        }

        public float TimingMarker => Mathf.Repeat((Frame.roundDuration - Frame.secondsLeft) * .55f, 1);

        private void UpdateObjective(PawnController pawn, float dt) // payphone logic
        {
            var index = NearestObjective(pawn.transform.position);
            if (index != pawn.State.objective)
            {
                pawn.State.objectiveProgress = 0;
            }
            pawn.State.objective = index;
            var pressed = pawn.Input.interactSequence != pawn.LastInteract;
            pawn.LastInteract = pawn.Input.interactSequence;
            if (!ObjectivesUnlocked || index < 0 || _cooldowns[index] > 0)
            {
                pawn.State.objectiveProgress = 0;
                return;
            }
            var from = pawn.transform.position + Vector3.up * 1.2f;
            var to = objectives[index].position + Vector3.up * 1.2f;
            if (Physics.Linecast(from, to, out var hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(objectives[index]) && !hit.transform.IsChildOf(pawn.transform))
            {
                pawn.State.objectiveProgress = 0;
                return;
            }
            if (index == 3)
            {
                if (!pressed)
                {
                    return;
                }
                if (TimingMarker < .3f || TimingMarker > .7f)
                {
                    return;
                }
                pawn.State.objectiveProgress = 1;
            }
            else
            {
                if (pawn.Input.horizontal != 0 || pawn.Input.vertical != 0)
                {
                    pawn.State.objectiveProgress = 0;
                    return;
                }
                
                pawn.State.objectiveProgress = pawn.Input.interact ? pawn.State.objectiveProgress + dt / 3f : 0; // if the player is holding E, add progress to the objective, else set it to zero!
              
                if (pawn.State.objectiveProgress < 1)
                {
                    return;
                }
            }
            _cooldowns[index] = 20;
            pawn.State.objectiveProgress = 0;
            var points = index == 3 ? MatchRules.TimingPoints : MatchRules.ObjectivePoints;
            Award(pawn.State.team, points);
            CompletedObjectives++;
            var frame = Frame;
            frame.notice = pawn.State.playerName + " used a payphone";
            Frame = frame;
        }
    }
}
