using System;

namespace VidyasagarEyeCare
{
    public enum EyeCareState
    {
        Working,
        Warning,
        LockedBreak,
        PausedByInstructor,
        IdlePaused,
        SystemAway
    }

    public sealed class TickResult
    {
        public bool StateChanged { get; set; }
        public EyeCareState PreviousState { get; set; }
        public EyeCareState CurrentState { get; set; }
        public double RemainingSeconds { get; set; }
        public bool PlayBreakStartSound { get; set; }
        public bool PlayBreakEndSound { get; set; }
        public bool CaptureForegroundWindow { get; set; }
        public bool RestorePreviousWindow { get; set; }

        public static TickResult Unchanged(EyeCareState state, double remaining)
        {
            TickResult r = new TickResult();
            r.StateChanged = false;
            r.PreviousState = state;
            r.CurrentState = state;
            r.RemainingSeconds = remaining;
            return r;
        }
    }

    public sealed class EyeCareController
    {
        private AppConfig _config;
        private readonly bool _testMode;

        private EyeCareState _state;
        private double _remainingSeconds;
        private double _workTotalSeconds;
        private double _warningTotalSeconds;
        private double _breakTotalSeconds;

        private double _preIdleRemainingWork;
        private bool _idleResetPending;

        private DateTime? _pauseEndUtc;
        private DateTime _breakFailsafeDeadlineUtc;

        private DateTime _awayStartedUtc;
        private EyeCareState _awayPreviousState;
        private double _awayRemainingSeconds;

        public EyeCareController(AppConfig config, bool testMode, DateTime utcNow)
        {
            if (config == null) throw new ArgumentNullException("config");
            _config = config;
            _testMode = testMode;
            ApplyTimingValues();

            _state = EyeCareState.Working;
            _remainingSeconds = _workTotalSeconds;
        }

        public bool TestMode
        {
            get { return _testMode; }
        }

        public AppConfig Config
        {
            get { return _config; }
        }

        public EyeCareState State
        {
            get { return _state; }
        }

        public double RemainingSeconds
        {
            get { return Math.Max(0, _remainingSeconds); }
        }

        public double TotalBreakSeconds
        {
            get { return _breakTotalSeconds; }
        }

        public double? PauseRemainingSeconds(DateTime utcNow)
        {
            if (_state != EyeCareState.PausedByInstructor || !_pauseEndUtc.HasValue)
            {
                return null;
            }
            return Math.Max(0, (_pauseEndUtc.Value - utcNow).TotalSeconds);
        }

        public void UpdateConfig(AppConfig config, DateTime utcNow)
        {
            if (config == null) throw new ArgumentNullException("config");
            _config = config;
            ApplyTimingValues();

            if (_state == EyeCareState.Working || _state == EyeCareState.Warning)
            {
                if (_remainingSeconds > _workTotalSeconds)
                {
                    _remainingSeconds = _workTotalSeconds;
                }
                if (_warningTotalSeconds > 0 && _remainingSeconds <= _warningTotalSeconds)
                {
                    _state = EyeCareState.Warning;
                }
                else
                {
                    _state = EyeCareState.Working;
                }
            }
            else if (_state == EyeCareState.IdlePaused && _preIdleRemainingWork > _workTotalSeconds)
            {
                _preIdleRemainingWork = _workTotalSeconds;
            }
        }

        private void ApplyTimingValues()
        {
            if (_testMode)
            {
                _workTotalSeconds = 25.0;
                _warningTotalSeconds = 10.0;
                _breakTotalSeconds = 15.0;
            }
            else
            {
                _workTotalSeconds = _config.WorkMinutes * 60.0;
                _breakTotalSeconds = _config.BreakSeconds;
                _warningTotalSeconds = Math.Min(_config.WarningSeconds, Math.Max(0.0, _workTotalSeconds - 1.0));
            }
        }

        public TickResult Tick(double elapsedSeconds, double idleSeconds, DateTime utcNow)
        {
            if (elapsedSeconds < 0) elapsedSeconds = 0;
            if (idleSeconds < 0) idleSeconds = 0;

            if (_state == EyeCareState.PausedByInstructor)
            {
                if (_pauseEndUtc.HasValue && utcNow >= _pauseEndUtc.Value)
                {
                    return EnterWorking(_workTotalSeconds, false, false);
                }
                return TickResult.Unchanged(_state, 0);
            }

            if (_state == EyeCareState.SystemAway)
            {
                return TickResult.Unchanged(_state, _awayRemainingSeconds);
            }

            if (_state == EyeCareState.IdlePaused)
            {
                if (!_testMode && _config.IdleResetSeconds > 0 && idleSeconds >= _config.IdleResetSeconds)
                {
                    _idleResetPending = true;
                }
                if (idleSeconds < 2.0)
                {
                    double nextRemaining = _idleResetPending ? _workTotalSeconds : _preIdleRemainingWork;
                    _idleResetPending = false;
                    return EnterWorkingOrWarning(nextRemaining);
                }
                return TickResult.Unchanged(_state, _preIdleRemainingWork);
            }

            if (_state == EyeCareState.LockedBreak)
            {
                _remainingSeconds -= elapsedSeconds;
                if (_remainingSeconds <= 0.0 || utcNow >= _breakFailsafeDeadlineUtc)
                {
                    return EnterWorking(_workTotalSeconds, true, true);
                }
                return TickResult.Unchanged(_state, _remainingSeconds);
            }

            // Working or Warning
            if (!_testMode && _config.IdlePauseSeconds > 0 && idleSeconds >= _config.IdlePauseSeconds)
            {
                EyeCareState prev = _state;
                _preIdleRemainingWork = Math.Max(1.0, _remainingSeconds);
                _idleResetPending = (_config.IdleResetSeconds > 0 && idleSeconds >= _config.IdleResetSeconds);
                _state = EyeCareState.IdlePaused;
                TickResult r = new TickResult();
                r.StateChanged = true;
                r.PreviousState = prev;
                r.CurrentState = _state;
                r.RemainingSeconds = _preIdleRemainingWork;
                return r;
            }

            _remainingSeconds -= elapsedSeconds;
            if (_remainingSeconds <= 0.0)
            {
                return EnterLockedBreak(_breakTotalSeconds, utcNow);
            }

            if (_state == EyeCareState.Working && _warningTotalSeconds > 0 && _remainingSeconds <= _warningTotalSeconds)
            {
                EyeCareState prev = _state;
                _state = EyeCareState.Warning;
                TickResult r = new TickResult();
                r.StateChanged = true;
                r.PreviousState = prev;
                r.CurrentState = _state;
                r.RemainingSeconds = _remainingSeconds;
                return r;
            }

            return TickResult.Unchanged(_state, _remainingSeconds);
        }

        public TickResult OnSystemAway(DateTime utcNow)
        {
            if (_state == EyeCareState.PausedByInstructor || _state == EyeCareState.SystemAway)
            {
                return TickResult.Unchanged(_state, _remainingSeconds);
            }

            EyeCareState prev = _state;
            _awayStartedUtc = utcNow;
            _awayPreviousState = prev;
            _awayRemainingSeconds = (prev == EyeCareState.IdlePaused) ? _preIdleRemainingWork : _remainingSeconds;
            _state = EyeCareState.SystemAway;

            TickResult r = new TickResult();
            r.StateChanged = true;
            r.PreviousState = prev;
            r.CurrentState = _state;
            r.RemainingSeconds = _awayRemainingSeconds;
            return r;
        }

        public TickResult OnSystemResume(DateTime utcNow)
        {
            if (_state != EyeCareState.SystemAway)
            {
                return TickResult.Unchanged(_state, _remainingSeconds);
            }

            double awaySeconds = Math.Max(0.0, (utcNow - _awayStartedUtc).TotalSeconds);
            bool restorePrev = (_awayPreviousState == EyeCareState.LockedBreak);

            if (awaySeconds >= _breakTotalSeconds)
            {
                _idleResetPending = false;
                return EnterWorking(_workTotalSeconds, false, restorePrev);
            }

            if (_awayPreviousState == EyeCareState.LockedBreak)
            {
                double rem = Math.Max(1.0, _awayRemainingSeconds);
                return EnterLockedBreak(rem, utcNow);
            }

            if (_awayPreviousState == EyeCareState.IdlePaused)
            {
                _preIdleRemainingWork = Math.Max(1.0, _awayRemainingSeconds);
                _state = EyeCareState.IdlePaused;
                TickResult r = new TickResult();
                r.StateChanged = true;
                r.PreviousState = EyeCareState.SystemAway;
                r.CurrentState = _state;
                r.RemainingSeconds = _preIdleRemainingWork;
                return r;
            }

            double workRem = Math.Max(1.0, _awayRemainingSeconds);
            return EnterWorkingOrWarning(workRem);
        }

        public TickResult TriggerBreakNow(DateTime utcNow)
        {
            _pauseEndUtc = null;
            _idleResetPending = false;
            return EnterLockedBreak(_breakTotalSeconds, utcNow);
        }

        public TickResult UnlockBreakEarly(DateTime utcNow)
        {
            bool wasLocked = (_state == EyeCareState.LockedBreak);
            _pauseEndUtc = null;
            _idleResetPending = false;
            return EnterWorking(_workTotalSeconds, false, wasLocked);
        }

        public TickResult Pause(TimeSpan? duration, DateTime utcNow)
        {
            EyeCareState prev = _state;
            _state = EyeCareState.PausedByInstructor;
            _pauseEndUtc = duration.HasValue ? (DateTime?)(utcNow.Add(duration.Value)) : null;
            _idleResetPending = false;

            TickResult r = new TickResult();
            r.StateChanged = (prev != _state);
            r.PreviousState = prev;
            r.CurrentState = _state;
            r.RemainingSeconds = 0;
            r.RestorePreviousWindow = (prev == EyeCareState.LockedBreak);
            return r;
        }

        public TickResult Resume(DateTime utcNow)
        {
            if (_state != EyeCareState.PausedByInstructor)
            {
                return TickResult.Unchanged(_state, _remainingSeconds);
            }
            _pauseEndUtc = null;
            _idleResetPending = false;
            return EnterWorking(_workTotalSeconds, false, false);
        }

        private TickResult EnterWorkingOrWarning(double workRemaining)
        {
            if (_warningTotalSeconds > 0 && workRemaining <= _warningTotalSeconds)
            {
                EyeCareState prev = _state;
                _state = EyeCareState.Warning;
                _remainingSeconds = workRemaining;
                TickResult r = new TickResult();
                r.StateChanged = (prev != _state);
                r.PreviousState = prev;
                r.CurrentState = _state;
                r.RemainingSeconds = _remainingSeconds;
                return r;
            }
            return EnterWorking(workRemaining, false, false);
        }

        private TickResult EnterWorking(double remaining, bool playEndSound, bool restorePreviousWindow)
        {
            EyeCareState prev = _state;
            _state = EyeCareState.Working;
            _remainingSeconds = remaining;
            _pauseEndUtc = null;

            TickResult r = new TickResult();
            r.StateChanged = (prev != _state);
            r.PreviousState = prev;
            r.CurrentState = _state;
            r.RemainingSeconds = _remainingSeconds;
            r.PlayBreakEndSound = playEndSound && _config.PlaySound;
            r.RestorePreviousWindow = restorePreviousWindow;
            return r;
        }

        private TickResult EnterLockedBreak(double durationSeconds, DateTime utcNow)
        {
            EyeCareState prev = _state;
            _state = EyeCareState.LockedBreak;
            _remainingSeconds = durationSeconds;
            _breakFailsafeDeadlineUtc = utcNow.AddSeconds(durationSeconds + 5.0);

            TickResult r = new TickResult();
            r.StateChanged = (prev != _state);
            r.PreviousState = prev;
            r.CurrentState = _state;
            r.RemainingSeconds = _remainingSeconds;
            r.CaptureForegroundWindow = (prev != EyeCareState.LockedBreak && prev != EyeCareState.SystemAway);
            r.PlayBreakStartSound = (prev != EyeCareState.LockedBreak && _config.PlaySound);
            return r;
        }
    }
}
