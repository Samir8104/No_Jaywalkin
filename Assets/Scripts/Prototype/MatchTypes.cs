using UnityEngine;

namespace NoJaywalking.Prototype
{
    public enum MatchPhase : byte { Waiting, Countdown, Playing, RoundOver, Finished }
    public enum PlayerRole : byte { Pedestrian, Driver }

    public static class MatchRules
    {
        public const int Rounds = 3;
        public const int MaxPlayers = 8;
        public const int Halves = 2;
        public const int KnockoutPoints = 2;
        public const int ObjectivePoints = 1;
        public const int TimingPoints = 1;
        public const int HalfWinPoints = 1;
        public const int SurvivalPoints = 1;
        public const float SurvivalInterval = 30;
        public const float ObjectiveWarmup = 15;
        public static PlayerRole Role(int team, int half) => team == half - 1 ? PlayerRole.Driver : PlayerRole.Pedestrian;
        public static string TeamName(int team) => team == 0 ? "Red" : "Blue";
        public static Color TeamColor(int team) => team == 0 ? new Color(.90f, .23f, .27f) : new Color(.23f, .51f, .94f);
    }

    public struct DriveCommand
    {
        public uint sequence;
        public float horizontal, vertical, yaw;
        public bool jump, interact, handbrake, boost, recover;
        public uint jumpSequence, interactSequence;
    }

    public struct MatchFrame
    {
        public int revision, round, half, redScore, blueScore, halfWinner, roundWinner;
        public MatchPhase phase;
        public float secondsLeft, roundDuration;
        public string notice;
        public float objective0, objective1, objective2, objective3;
    }

    public struct PawnFrame
    {
        public uint tick;
        public int slot, team, round, half;
        public string playerName;
        public bool active, alive, bot, boosting;
        public PlayerRole role;
        public Vector3 position, velocity, knockoutVelocity, knockoutPoint;
        public Quaternion rotation;
        public float boostFuel, objectiveProgress, recoveryProgress;
        public int objective;
        public Vector3 wheel0, wheel1, wheel2, wheel3;
        public Quaternion spin0, spin1, spin2, spin3;
    }
}
