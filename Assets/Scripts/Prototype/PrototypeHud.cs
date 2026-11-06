using UnityEngine;

namespace NoJaywalking.Prototype
{
    public sealed class PrototypeHud : MonoBehaviour
    {
        public PrototypeMatch match;
        private string _notice;
        private float _noticeUntil;
        private float _needleMph;
        private PrototypePawn _speedPawn;
        private PrototypeMatch _scoreMatch;
        private int _redScore, _blueScore;
        private readonly int[] _scoreGains = new int[2];
        private readonly float[] _scoreGainStarted = new float[2];
        private const float ScoreGainDuration = 1.25f;
        public float SpeedMph { get; private set; }

        private void LateUpdate()
        {
            TrackScoreGains();
            var pawn = match ? match.LocalPawn : null;
            // Clients have kinematic cars, so their replicated velocity is the speed source.
            // The host samples live physics after simulation instead of a previous pawn snapshot.
            SpeedMph = pawn && pawn.State.role == PlayerRole.Driver
                ? (pawn.Authority && pawn.car ? pawn.car.Speed : pawn.State.velocity.magnitude) * PrototypeSpeedometer.MetresPerSecondToMph : 0;
            if (_speedPawn != pawn || !pawn || pawn.State.role != PlayerRole.Driver)
            {
                _needleMph = SpeedMph;
            }
            _speedPawn = pawn;
            _needleMph = Mathf.Lerp(_needleMph,SpeedMph,1-Mathf.Exp(-12*Time.unscaledDeltaTime));
            if (!match || match.Frame.notice == _notice)
            {
                return;
            }
            _notice = match.Frame.notice;
            _noticeUntil = Time.unscaledTime + 3;
        }

        private void TrackScoreGains()
        {
            if (!match)
            {
                _scoreMatch = null;
                return;
            }
            var frame = match.Frame;
            // Establish a baseline on join; a reset/rematch clears old celebrations.
            if (_scoreMatch != match || frame.redScore < _redScore || frame.blueScore < _blueScore)
            {
                _scoreMatch = match;
                _scoreGains[0] = _scoreGains[1] = 0;
            }
            else
            {
                ShowScoreGain(0,frame.redScore-_redScore);
                ShowScoreGain(1,frame.blueScore-_blueScore);
            }
            _redScore = frame.redScore;
            _blueScore = frame.blueScore;
        }

        private void ShowScoreGain(int team,int points)
        {
            if (points <= 0)
            {
                return;
            }
            _scoreGains[team] = points;
            _scoreGainStarted[team] = Time.unscaledTime;
        }

        private void OnGUI() => DrawUi();
        public void DrawUi()
        {
            if (!match)
            {
                return;
            }
            var previous = PrototypeGui.Begin();
            var frame = match.Frame;
            var pawn = match.LocalPawn;
            PrototypeGui.Box(new Rect(424,14,432,72),new Color(.035f,.047f,.065f,.88f));
            TeamScore(0,440,frame.redScore);
            TeamScore(1,740,frame.blueScore);
            DrawTimer(frame);
            if (pawn)
            {
                if (frame.phase == MatchPhase.Playing && pawn.State.role == PlayerRole.Driver)
                {
                    PrototypeSpeedometer.Draw(new Rect(1092,494,164,164),SpeedMph,
                        _needleMph,pawn.State.boostFuel/4,MatchRules.TeamColor(pawn.State.team));
                    if (Vector3.Dot(pawn.car.transform.up,Vector3.up) < .45f)
                    {
                        Prompt("Hold R to reset",pawn.State.recoveryProgress,MatchRules.TeamColor(pawn.State.team));
                    }
                }
                else if (pawn.State.alive && frame.phase == MatchPhase.Playing)
                {
                    PrototypeGui.Fill(new Rect(639,359,2,2),PrototypeGui.Paper);
                    var objective = match.NearestObjective(pawn.transform.position);
                    if (objective >= 0)
                    {
                        var cooldown = match.ObjectiveCooldown(objective);
                        if (!match.ObjectivesUnlocked)
                        {
                            Prompt("Payphones locked",-1,PrototypeGui.Muted);
                        }
                        else if (cooldown > 0)
                        {
                            Prompt("Payphone recharging",-1,PrototypeGui.Muted);
                        }
                        else if (objective != 3)
                        {
                            Prompt("Hold E to use payphone",pawn.State.objectiveProgress,MatchRules.TeamColor(pawn.State.team));
                        }
                        else
                        {
                            Prompt("Press E on green",-1,PrototypeGui.Paper);
                            var bar = new Rect(532,674,216,3);
                            PrototypeGui.Progress(bar,1,new Color(.3f,.34f,.4f));
                            PrototypeGui.Fill(new Rect(bar.x+bar.width*.3f,bar.y,bar.width*.4f,bar.height),new Color(.3f,.8f,.47f));
                            PrototypeGui.Fill(new Rect(bar.x+bar.width*match.TimingMarker-1,bar.y-2,2,7),PrototypeGui.Paper);
                        }
                    }
                }
                if (!pawn.State.alive && frame.phase == MatchPhase.Playing)
                {
                    Prompt(match.ShowingDeathView ? "Eliminated" : "Spectating  ·  Tab to change player",-1,PrototypeGui.Paper);
                }
            }
            if (frame.phase == MatchPhase.Playing && Time.unscaledTime < _noticeUntil && !string.IsNullOrEmpty(_notice))
            {
                PrototypeGui.Label(new Rect(450,78,380,24),_notice,13,null,false,TextAnchor.MiddleCenter);
            }
            if (frame.phase == MatchPhase.Waiting)
            {
                Panel("Waiting for players","The match starts with two players.");
            }
            else if (frame.phase == MatchPhase.Countdown)
            {
                PrototypeGui.Label(new Rect(440,275,400,112),Mathf.CeilToInt(Mathf.Max(0,frame.secondsLeft)).ToString(),80,null,true,TextAnchor.MiddleCenter);
            }
            else if (frame.phase == MatchPhase.RoundOver && !match.ShowingDeathView)
            {
                Winner(frame.half == MatchRules.Halves ? frame.roundWinner : frame.halfWinner);
            }
            else if (frame.phase == MatchPhase.Finished)
            {
                Winner(frame.redScore == frame.blueScore ? -1 : frame.redScore > frame.blueScore ? 0 : 1);
                if (match.Authority && PrototypeGui.Button(new Rect(492,397,296,42),"Play again"))
                {
                    match.Rematch();
                }
                if (PrototypeGui.Button(new Rect(492,450,296,42),"Main menu"))
                {
                    PrototypeSession.ReturnToMenu();
                }
            }
            if (match.Paused)
            {
                PrototypeGui.Box(new Rect(0,0,1280,720),new Color(.02f,.025f,.04f,.55f));
                Panel("Menu","",350);
                PrototypeGui.Label(new Rect(489,393,302,100),pawn && pawn.State.role == PlayerRole.Driver
                    ? "WASD  Drive\nSpace  Handbrake\nShift  Boost\nHold R  Reset when flipped"
                    : "WASD  Walk\nMouse  Look\nSpace  Jump\nE  Payphone objectives",16,PrototypeGui.Muted);
                if (PrototypeGui.Button(new Rect(492,535,296,42),"Leave match"))
                {
                    PrototypeSession.ReturnToMenu();
                }
            }
            PrototypeGui.End(previous);
        }

        public static string FormatTime(float seconds)
        {
            var totalSeconds = Mathf.CeilToInt(Mathf.Max(0,seconds));
            return $"{totalSeconds/60:00}:{totalSeconds%60:00}";
        }

        private void DrawTimer(MatchFrame frame)
        {
            PrototypeGui.Label(new Rect(568,19,144,39),FormatTime(match.DisplaySecondsLeft),28,
                PrototypeGui.Paper,false,TextAnchor.MiddleCenter,PrototypeGui.NumberFont);
            PrototypeGui.Label(new Rect(559,61,162,16),$"ROUND {Mathf.Max(1,frame.round)}  ·  HALF {Mathf.Max(1,frame.half)}",
                10,PrototypeGui.Muted,false,TextAnchor.MiddleCenter);
        }

        private void TeamScore(int team,float x,int score)
        {
            var color = MatchRules.TeamColor(team);
            var role = MatchRules.Role(team,Mathf.Max(1,match.Frame.half));
            PrototypeGui.Fill(new Rect(x-8,28,2,38),color);
            PrototypeGui.Icon(new Rect(x,26,16,16),role == PlayerRole.Driver ? PrototypeGui.IconKind.Car : PrototypeGui.IconKind.Person,color);
            PrototypeGui.Label(new Rect(x+22,25,36,19),MatchRules.TeamName(team).ToUpperInvariant(),11,PrototypeGui.Paper,false,TextAnchor.MiddleLeft);
            PrototypeGui.Label(new Rect(x+60,19,40,38),score.ToString(),32,color,false,TextAnchor.MiddleCenter,PrototypeGui.NumberFont);
            DrawScoreGain(team,x,color);
            if (role != PlayerRole.Pedestrian)
            {
                return;
            }
            var count = 0;
            foreach (var pawn in match.Pawns)
            {
                if (pawn && pawn.State.active && pawn.State.team == team)
                {
                    count++;
                }
            }
            // Keep survivor icons under the team name, leaving room below its score.
            var left = x + (56-count*13)/2;
            foreach (var pawn in match.Pawns)
            {
                if (!pawn || !pawn.State.active || pawn.State.team != team)
                {
                    continue;
                }
                PrototypeGui.Icon(new Rect(left,53,12,18),PrototypeGui.IconKind.Person,
                    pawn.State.alive ? color : new Color(color.r,color.g,color.b,.75f),pawn.State.alive);
                left += 13;
            }
        }

        private void DrawScoreGain(int team,float x,Color color)
        {
            var elapsed = Time.unscaledTime - _scoreGainStarted[team];
            if (_scoreGains[team] <= 0 || elapsed >= ScoreGainDuration)
            {
                return;
            }
            var progress = Mathf.Clamp01(elapsed / ScoreGainDuration);
            var rise = 1-Mathf.Pow(1-progress,3);
            var pop = Mathf.Sin(Mathf.Clamp01(elapsed/.3f)*Mathf.PI);
            color.a = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,1,progress));
            PrototypeGui.Label(new Rect(x+54,67-rise*6,52,20),"+" + _scoreGains[team],
                Mathf.RoundToInt(16+4*pop),color,false,TextAnchor.MiddleCenter,PrototypeGui.NumberFont);
        }

        private static void Winner(int team)
        {
            PrototypeGui.Label(new Rect(280,268,720,105),team < 0 ? "Draw" : MatchRules.TeamName(team) + " win",
                68,team < 0 ? PrototypeGui.Paper : MatchRules.TeamColor(team),true,TextAnchor.MiddleCenter);
        }

        private static void Panel(string title,string subtitle,float height = 146)
        {
            PrototypeGui.Box(new Rect(464,250,352,height),PrototypeGui.Ink);
            PrototypeGui.Label(new Rect(488,278,304,36),title,24,null,true,TextAnchor.MiddleCenter);
            PrototypeGui.Label(new Rect(488,326,304,52),subtitle,16,PrototypeGui.Muted,false,TextAnchor.UpperCenter);
        }

        private static void Prompt(string text,float progress,Color color)
        {
            PrototypeGui.Fill(new Rect(505,640,270,32),new Color(.045f,.055f,.07f,.78f));
            PrototypeGui.Label(new Rect(519,645,242,22),text,14,null,false,TextAnchor.MiddleCenter);
            if (progress >= 0)
            {
                PrototypeGui.Progress(new Rect(532,670,216,2),progress,color);
            }
        }
    }
}
