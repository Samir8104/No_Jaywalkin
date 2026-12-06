using UnityEngine;

namespace NoJaywalking
{
    internal static class BotController
    {
        internal static DriveCommand ReadCommand(PawnController pawn, PawnController[] pawns,
            Transform[] objectives, float[] cooldowns, int round, float timingMarker)
        {
            var command = pawn.Input;
            command.sequence++;
            command.boost = command.recover = command.handbrake = command.interact = false;
            if (pawn.State.role == PlayerRole.Driver)
            {
                PawnController target = null;
                var distance = float.MaxValue;
                foreach (var other in pawns)
                {
                    if (!other || !other.State.alive || other.State.role != PlayerRole.Pedestrian)
                    {
                        continue;
                    }
                    var d = Vector3.Distance(pawn.transform.position, other.transform.position);
                    if (d < distance)
                    {
                        target = other;
                        distance = d;
                    }
                }
                if (!target)
                {
                    command.vertical = command.horizontal = 0;
                    return command;
                }
                var direction = target.transform.position + target.State.velocity * .25f - pawn.transform.position;
                var angle = Vector3.SignedAngle(pawn.transform.forward, direction, Vector3.up);
                command.horizontal = Mathf.Clamp(angle / 35, -1, 1);
                command.vertical = Mathf.Abs(angle) > 110 && pawn.car.Speed < 3 ? -.65f : .75f;
                if (command.vertical < 0)
                {
                    command.horizontal *= -1;
                }
                command.boost = distance > 18 && Mathf.Abs(angle) < 12;
                command.recover = Vector3.Dot(pawn.transform.up, Vector3.up) < .45f;
            }
            else
            {
                var goal = (pawn.State.slot + round) % 4;
                for (var i = 0; i < 4 && cooldowns[goal] > 0; i++) goal = (goal + 1) % 4;
                var direction = objectives[goal].position - pawn.transform.position;
                var distance = new Vector2(direction.x, direction.z).magnitude;
                foreach (var other in pawns)
                {
                    if (!other || other.State.role != PlayerRole.Driver)
                    {
                        continue;
                    }
                    var away = pawn.transform.position - other.transform.position;
                    if (away.magnitude < 10)
                    {
                        direction += away.normalized * (10 - away.magnitude) * 3;
                    }
                }
                command.yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                command.horizontal = 0;
                command.vertical = distance > 2 ? 1 : 0;
                command.interact = distance < 2.6f;
                if (command.interact && goal == 3 && timingMarker > .4f && timingMarker < .6f)
                {
                    command.interactSequence++;
                }
            }
            return command;
        }
    }
}
