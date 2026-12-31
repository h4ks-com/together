using System;
using System.Diagnostics;
using LiteNetLib;

namespace Together.Net
{
    /// <summary>
    /// Sends one file to the others in the room, a piece at a time, as fast as the line takes it. The network library lets
    /// 64 small packets travel at once in each of its lanes, and waits for word that they came: over a line of 100 ms each
    /// way that is 240 KB a second, however wide the line, and an avatar took minutes. So the pieces go by four lanes at
    /// once. And they go when word comes that earlier ones have arrived, on the network's own thread, not once a frame: a
    /// game that is loading its world has frames of seconds.
    /// It keeps an eye on how long the pieces take: when they begin to queue up somewhere on the way, voices and movements
    /// stand in the same queue, so fewer go at once.
    /// </summary>
    public sealed class FileOut
    {
        public const int PieceSize = 16000;
        static readonly (byte channel, DeliveryMethod how)[] Lanes =
        {      // (the first one keeps them in order, for games from before this that take them no other way)
            (1, DeliveryMethod.ReliableOrdered), (1, DeliveryMethod.ReliableUnordered), (2, DeliveryMethod.ReliableUnordered), (3, DeliveryMethod.ReliableUnordered),
        };
        const float Least = 2f, PerLane = 4f;

        /// <summary>Sends the piece from this place, this long, by this lane, and calls back (on any thread) when it has
        /// arrived. False: there is no line any more.</summary>
        public delegate bool Send(int offset, int length, byte channel, DeliveryMethod how, Action arrived);

        readonly object _lock = new object();
        readonly Send _send;
        readonly int _size, _pieces;
        readonly Stopwatch _clock = Stopwatch.StartNew();
        int _next, _left, _flying, _lane;
        bool _inOrder, _again, _againInOrder;
        double _window = 6, _fastest = double.MaxValue, _slowedAt;

        public FileOut(int size, Send send) { _size = size; _send = send; _pieces = (size + PieceSize - 1) / PieceSize; }

        /// <summary>Everybody who asked for it has it.</summary>
        public bool Idle { get { lock (_lock) return _left == 0 && _flying == 0; } }

        /// <summary>Somebody wants it. anyOrder: their game takes the pieces as they come.</summary>
        public void Wanted(bool anyOrder)
        {
            lock (_lock)
            {
                if (_left == 0) { _inOrder = !anyOrder; _next = 0; _left = _pieces; }
                else if (anyOrder && !_inOrder) _left = _pieces;      // (part-way through for someone else: once around from here)
                else { _again = true; _againInOrder |= !anyOrder; }
            }
            Pump();
        }

        /// <summary>Nobody wants it any more.</summary>
        public void Stop() { lock (_lock) { _left = 0; _again = false; } }

        void Pump()
        {
            lock (_lock)
            {
                while (_left > 0 && _flying < (int)(_inOrder ? Math.Min(_window, PerLane) : _window))
                {
                    int offset = _next * PieceSize; var lane = Lanes[_inOrder ? 0 : _lane++ % Lanes.Length];
                    double at = _clock.Elapsed.TotalSeconds;
                    _flying++;
                    if (!_send(offset, Math.Min(PieceSize, _size - offset), lane.channel, lane.how, () => Arrived(at))) { _left = 0; _flying = 0; _again = false; return; }
                    _next = (_next + 1) % _pieces;
                    if (--_left == 0 && _again) { _inOrder = _againInOrder; _again = _againInOrder = false; _next = 0; _left = _pieces; }
                }
            }
        }

        void Arrived(double sent)
        {
            lock (_lock)
            {
                if (_flying > 0) _flying--;
                double now = _clock.Elapsed.TotalSeconds, took = now - sent;
                _fastest = Math.Min(_fastest, took);
                if (took < _fastest + 0.08) _window = Math.Min(PerLane * Lanes.Length, _window + 0.5);
                else if (took > _fastest + 0.2 && now - _slowedAt > took) { _window = Math.Max(Least, _window * 0.7); _slowedAt = now; }
            }
            Pump();
        }
    }
}
