using System;

namespace LeagueSandbox.GameServer.Scripting.CSharp
{
    // Timers use simulation time: public durations/seeks are seconds, Update is milliseconds.
    public class GameScriptTimer
    {
        private readonly double _durationMilliseconds;
        private double _currentTimeMilliseconds;
        private Action _callback;
        private bool _remove;
        public GameScriptTimer(float duration, Action callback)
        {
            if (float.IsNaN(duration) || float.IsInfinity(duration) || duration < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(duration));
            }
            // Convert the public seconds value once. Accumulating milliseconds
            // directly avoids float drift from converting every update to seconds.
            _durationMilliseconds = duration * 1000f;
            _callback = callback ?? throw new ArgumentNullException(nameof(callback));
        }

        public void SetCallback(Action callback)
        {
            _callback = callback ?? throw new ArgumentNullException(nameof(callback));
        }

        public void Update(float diff)
        {
            if (float.IsNaN(diff) || float.IsInfinity(diff) || diff < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(diff));
            }
            if (_remove) return;
            _currentTimeMilliseconds += diff;
            if (_currentTimeMilliseconds >= _durationMilliseconds && !_remove)
            {
                _remove = true;
                _callback();
            }
        }

        public double GetPercentageFinished()
        {
            if (_durationMilliseconds == 0) return _remove ? 100.0 : 0.0;
            return _currentTimeMilliseconds / _durationMilliseconds * 100.0;
        }

        public float GetCurrentTime()
        {
            return (float)(_currentTimeMilliseconds / 1000.0);
        }

        public void SetTimeTo(float time)
        {
            if (float.IsNaN(time) || float.IsInfinity(time) || time < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(time));
            }
            _currentTimeMilliseconds = time * 1000f;
        }

        public void EndTimerNow()
        {
            if (_remove) return;
            _currentTimeMilliseconds = _durationMilliseconds;
            _remove = true;
            _callback();
        }

        public void EndTimerWithoutCallback()
        {
            _currentTimeMilliseconds = _durationMilliseconds;
            _remove = true;
        }

        public bool IsDead()
        {
            return _remove;
        }
    }
}
