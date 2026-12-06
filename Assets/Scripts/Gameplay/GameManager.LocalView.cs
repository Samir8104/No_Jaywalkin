using NoJaywalking.Vehicles;
using UnityEngine;

namespace NoJaywalking
{
    public sealed partial class GameManager
    {
        public const float DeathFirstPersonSeconds = 2;
        public bool ShowingDeathView => LocalPawn && !LocalPawn.State.alive &&
            LocalPawn.State.role == PlayerRole.Pedestrian && LocalPawn.Ragdoll &&
            Time.unscaledTime - LocalPawn.KnockoutTime < DeathFirstPersonSeconds &&
            Frame.phase is MatchPhase.Playing or MatchPhase.RoundOver;

        private int _spectateSlot;
        private CarFollowCameraController _chaseCamera;
        private RagdollController _deathRagdoll;
        private Quaternion _deathLook;

        private void LateUpdate()
        {
            if (!LocalPawn || !gameCamera)
            {
                return;
            }
            foreach (var pawn in Pawns)
            {
                if (pawn)
                {
                    pawn.HideLocalBody(pawn == LocalPawn && pawn.State.alive && pawn.State.role == PlayerRole.Pedestrian);
                    if(pawn == LocalPawn) // hide YOUR username and only yours
                    {
                        pawn.usernameText.enabled = false;
                    }
                    pawn.usernameText.transform.rotation = gameCamera.transform.rotation;

                }
            }
            if (ShowingDeathView)
            {
                var ragdoll = LocalPawn.Ragdoll;
                if (_deathRagdoll != ragdoll)
                {
                    _deathRagdoll = ragdoll;
                    _deathLook = Quaternion.Inverse(LocalPawn.transform.rotation) * gameCamera.transform.rotation;
                }
                ragdoll.HideHead(true);
                gameCamera.transform.position = ragdoll.Head.TransformPoint(new Vector3(0,.025f,.21f));
                gameCamera.transform.rotation = ragdoll.Head.rotation * _deathLook;
                gameCamera.fieldOfView = 78;
                _chaseCamera.ResetFollow();
                return;
            }
            if (_deathRagdoll)
            {
                _deathRagdoll.HideHead(false);
            }
            _deathRagdoll = null;
            var target = LocalPawn;
            if (!target.State.alive)
            {
                for (var i = 0; i < Pawns.Length; i++)
                {
                    var candidate = Pawns[(_spectateSlot + i) % Pawns.Length];
                    if (candidate && candidate.State.alive)
                    {
                        target = candidate;
                        break;
                    }
                }
            }
            if (target == LocalPawn && target.State.alive && target.State.role == PlayerRole.Pedestrian)
            {
                gameCamera.transform.position = target.transform.position + Vector3.up * 1.73f;
                gameCamera.transform.rotation = Quaternion.Euler(_pitch, _yaw, 0);
                gameCamera.fieldOfView = 78;
                _chaseCamera.ResetFollow();
            }
            else
            {
                // Follow the rendered car transform. The pawn root updates on physics ticks.
                var driver = target.State.role == PlayerRole.Driver;
                _chaseCamera.Follow(driver ? target.car.transform : target.transform, driver ? target.car.Body : null,
                    target.State.velocity.magnitude, target.State.boosting, target.State.round * 2 + target.State.half, Time.deltaTime);
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && _pausedForFocus)
            {
                Resume();
            }
            if (!focused && !GameSessionManager.TestMode)
            {
                _pausedForFocus |= !Paused;
                Paused = true;
            }
        }
    }
}
