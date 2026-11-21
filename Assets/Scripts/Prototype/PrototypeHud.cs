using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NoJaywalking.Prototype
{
    // The layout lives in Game UI.prefab. This component only displays match state.
    public sealed class PrototypeHud : MonoBehaviour
    {
        [System.Serializable]
        public sealed class TeamDisplay
        {
            public TMP_Text score, gain;
            public Image role;
            public Image[] survivors;
            [System.NonSerialized] public Vector2 gainPosition;
            [System.NonSerialized] public float gainSize;
        }

        public PrototypeMatch match;
        [Header("Scoreboard")]
        public TeamDisplay[] teams;
        public TMP_Text timer, roundCaption, notice;
        public Sprite pedestrianIcon, eliminatedIcon, carIcon;
        [Header("In-game prompts")]
        public GameObject crosshair, promptPanel, progressTrack, timingBar;
        public TMP_Text promptText;
        public Image progressFill;
        public RectTransform timingMarker;
        public PrototypeSpeedometer speedometer;
        [Header("Screens")]
        public GameObject waitingPanel, countdownPanel, resultsPanel, pausePanel;
        public TMP_Text countdownText, winnerText;
        public Button rematchButton, menuButton, resumeButton;
        public GameObject pedestrianControls, drivingControls;
        [Header("Prompt wording")]
        public string lockedPrompt = "Payphones locked";
        public string cooldownPrompt = "Payphone recharging";
        public string usePrompt = "Hold E / Square to use payphone";
        public string timingPrompt = "Press E / Square on green";
        public string recoverPrompt = "Hold R / Triangle to reset";
        public string eliminatedPrompt = "Eliminated";
        public string spectatingPrompt = "Spectating  ·  Tab / R1 to change player";
        public string roundFormat = "ROUND {0}  ·  HALF {1}";
        public string winnerFormat = "{0} win";
        public string drawText = "Draw";

        private string _notice;
        private float _noticeUntil, _needleMph;
        private PrototypePawn _speedPawn;
        private PrototypeMatch _scoreMatch;
        private int _redScore, _blueScore;
        private readonly int[] _scoreGains = new int[2];
        private readonly float[] _scoreGainStarted = new float[2];
        private const float ScoreGainDuration = 1.25f;
        private bool _wasPaused, _wasFinished;
        private bool _promptVisible;
        public float SpeedMph { get; private set; }

        private void Awake()
        {
            foreach (var team in teams)
            {
                team.gainPosition = team.gain.rectTransform.anchoredPosition;
                team.gainSize = team.gain.fontSize;
            }
        }

        private void LateUpdate()
        {
            TrackScoreGains();
            var pawn = match ? match.LocalPawn : null;
            // Replicated cars are kinematic on clients. The host can read live physics.
            SpeedMph = pawn && pawn.State.role == PlayerRole.Driver
                ? (pawn.Authority && pawn.car ? pawn.car.Speed : pawn.State.velocity.magnitude)
                  * PrototypeSpeedometer.MetresPerSecondToMph : 0;
            if (_speedPawn != pawn || !pawn || pawn.State.role != PlayerRole.Driver)
            {
                _needleMph = SpeedMph;
            }
            _speedPawn = pawn;
            _needleMph = Mathf.Lerp(_needleMph, SpeedMph, 1 - Mathf.Exp(-12 * Time.unscaledDeltaTime));
            if (match && match.Frame.notice != _notice)
            {
                _notice = match.Frame.notice;
                _noticeUntil = Time.unscaledTime + 3;
            }
            DrawUi();
        }

        private void TrackScoreGains()
        {
            if (!match)
            {
                _scoreMatch = null;
                return;
            }
            var frame = match.Frame;
            if (_scoreMatch != match || frame.redScore < _redScore || frame.blueScore < _blueScore)
            {
                _scoreMatch = match;
                _scoreGains[0] = _scoreGains[1] = 0;
            }
            else
            {
                ShowScoreGain(0, frame.redScore - _redScore);
                ShowScoreGain(1, frame.blueScore - _blueScore);
            }
            _redScore = frame.redScore;
            _blueScore = frame.blueScore;
        }

        private void ShowScoreGain(int team, int points)
        {
            if (points <= 0)
            {
                return;
            }
            _scoreGains[team] = points;
            _scoreGainStarted[team] = Time.unscaledTime;
        }

        // Kept as an explicit refresh entry point for UI previews and smoke tests.
        public void DrawUi()
        {
            if (!match)
            {
                return;
            }
            var frame = match.Frame;
            var pawn = match.LocalPawn;
            timer.text = FormatTime(match.DisplaySecondsLeft);
            roundCaption.text = string.Format(roundFormat, Mathf.Max(1, frame.round), Mathf.Max(1, frame.half));
            for (var team = 0; team < teams.Length; team++)
            {
                RefreshTeam(team);
            }
            _promptVisible = false;
            Show(crosshair, pawn && pawn.State.alive && pawn.State.role == PlayerRole.Pedestrian && frame.phase == MatchPhase.Playing);
            Show(speedometer.gameObject, pawn && pawn.State.role == PlayerRole.Driver && frame.phase == MatchPhase.Playing);
            if (pawn && frame.phase == MatchPhase.Playing)
            {
                var color = MatchRules.TeamColor(pawn.State.team);
                if (pawn.State.role == PlayerRole.Driver)
                {
                    speedometer.Refresh(SpeedMph, _needleMph, pawn.State.boostFuel / 4, color);
                    if (pawn.car && (pawn.State.recoveryProgress > 0 || Vector3.Dot(pawn.car.transform.up, Vector3.up) < .45f))
                    {
                        Prompt(recoverPrompt, pawn.State.recoveryProgress, color);
                    }
                }
                else if (pawn.State.alive)
                {
                    var objective = match.NearestObjective(pawn.transform.position);
                    if (objective >= 0)
                    {
                        if (!match.ObjectivesUnlocked)
                        {
                            Prompt(lockedPrompt, -1, PrototypeGui.Muted);
                        }
                        else if (match.ObjectiveCooldown(objective) > 0)
                        {
                            Prompt(cooldownPrompt, -1, PrototypeGui.Muted);
                        }
                        else if (objective != 3)
                        {
                            Prompt(usePrompt, pawn.State.objectiveProgress, color);
                        }
                        else
                        {
                            Prompt(timingPrompt, -1, PrototypeGui.Paper);
                            Show(timingBar, true);
                            var markerPosition = timingMarker.anchorMin;
                            markerPosition.x = match.TimingMarker;
                            timingMarker.anchorMin = timingMarker.anchorMax = markerPosition;
                        }
                    }
                }
                if (!pawn.State.alive)
                {
                    Prompt(match.ShowingDeathView ? eliminatedPrompt : spectatingPrompt, -1, PrototypeGui.Paper);
                }
            }
            Show(promptPanel, _promptVisible);
            notice.text = _notice;
            Show(notice.gameObject, frame.phase == MatchPhase.Playing && Time.unscaledTime < _noticeUntil && !string.IsNullOrEmpty(_notice));
            Show(waitingPanel, frame.phase == MatchPhase.Waiting);
            Show(countdownPanel, frame.phase == MatchPhase.Countdown);
            countdownText.text = Mathf.CeilToInt(Mathf.Max(0, frame.secondsLeft)).ToString();
            var finished = frame.phase == MatchPhase.Finished;
            Show(resultsPanel, finished || (frame.phase == MatchPhase.RoundOver && !match.ShowingDeathView));
            var winner = finished ? (frame.redScore == frame.blueScore ? -1 : frame.redScore > frame.blueScore ? 0 : 1)
                : frame.half == MatchRules.Halves ? frame.roundWinner : frame.halfWinner;
            winnerText.text = winner < 0 ? drawText : string.Format(winnerFormat, MatchRules.TeamName(winner));
            winnerText.color = winner < 0 ? PrototypeGui.Paper : MatchRules.TeamColor(winner);
            Show(rematchButton.gameObject, finished && match.Authority);
            Show(menuButton.gameObject, finished);
            Show(pausePanel, match.Paused);
            var driving = pawn && pawn.State.role == PlayerRole.Driver;
            Show(drivingControls, driving);
            Show(pedestrianControls, !driving);
            if (match.Paused && !_wasPaused)
            {
                Select(resumeButton);
            }
            else if (finished && (!_wasFinished || _wasPaused) && !match.Paused)
            {
                Select(match.Authority ? rematchButton : menuButton);
            }
            _wasPaused = match.Paused;
            _wasFinished = finished;
        }

        private void RefreshTeam(int team)
        {
            var display = teams[team];
            var color = MatchRules.TeamColor(team);
            display.score.text = (team == 0 ? match.Frame.redScore : match.Frame.blueScore).ToString();
            display.score.color = color;
            var pedestrian = MatchRules.Role(team, Mathf.Max(1, match.Frame.half)) == PlayerRole.Pedestrian;
            display.role.sprite = pedestrian ? pedestrianIcon : carIcon;
            display.role.color = color;
            var count = 0;
            foreach (var pawn in match.Pawns)
            {
                if (!pedestrian || !pawn || !pawn.State.active || pawn.State.team != team || count >= display.survivors.Length)
                {
                    continue;
                }
                var icon = display.survivors[count++];
                icon.sprite = pawn.State.alive ? pedestrianIcon : eliminatedIcon;
                icon.color = pawn.State.alive ? color : new Color(color.r, color.g, color.b, .75f);
            }
            for (var i = 0; i < display.survivors.Length; i++)
            {
                Show(display.survivors[i].gameObject, i < count);
            }
            var elapsed = Time.unscaledTime - _scoreGainStarted[team];
            Show(display.gain.gameObject, _scoreGains[team] > 0 && elapsed < ScoreGainDuration);
            if (display.gain.gameObject.activeSelf)
            {
                var progress = Mathf.Clamp01(elapsed / ScoreGainDuration);
                var pop = Mathf.Sin(Mathf.Clamp01(elapsed / .3f) * Mathf.PI);
                color.a = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, 1, progress));
                display.gain.text = "+" + _scoreGains[team];
                display.gain.color = color;
                display.gain.fontSize = display.gainSize + 4 * pop;
                display.gain.rectTransform.anchoredPosition = display.gainPosition + Vector2.up * (1 - Mathf.Pow(1 - progress, 3)) * 6;
            }
        }

        private void Prompt(string text, float progress, Color color)
        {
            _promptVisible = true;
            promptText.text = text;
            Show(progressTrack, progress >= 0);
            Show(timingBar, false);
            progressFill.fillAmount = Mathf.Clamp01(progress);
            progressFill.color = color;
        }

        private static void Select(Button button)
        {
            if (EventSystem.current)
            {
                EventSystem.current.SetSelectedGameObject(button.gameObject);
            }
        }

        private static void Show(GameObject target, bool visible)
        {
            if (target.activeSelf != visible)
            {
                target.SetActive(visible);
            }
        }

        public void Resume()
        {
            match.Resume();
        }

        public void Rematch()
        {
            match.Rematch();
        }

        public void LeaveMatch()
        {
            PrototypeSession.ReturnToMenu();
        }

        public static string FormatTime(float seconds)
        {
            var totalSeconds = Mathf.CeilToInt(Mathf.Max(0, seconds));
            return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
        }
    }
}
