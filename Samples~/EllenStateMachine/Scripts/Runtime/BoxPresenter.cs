using UnityEngine;

namespace MyGameDevTools.StateMachine.Samples
{
    /// <summary>Shows a box's state: a shake when struck, flying pieces when broken, a scale-in when it respawns.</summary>
    /// <remarks>
    /// Presentation only, and driven by ticks in state rather than physics, so a broken box falls apart the same
    /// way every time, at any frame rate.
    /// </remarks>
    public sealed class BoxPresenter
    {
        const float Gravity = -14f;

        readonly BoxBody _body;
        readonly Transform[] _pieces;
        readonly Vector3[] _restPositions;
        readonly Quaternion[] _restRotations;
        readonly Vector3[] _velocities;
        readonly Vector3[] _spins;
        readonly Vector3 _intactPosition;

        public BoxPresenter(BoxBody body)
        {
            _body = body;
            _intactPosition = body.Intact.transform.localPosition;

            Transform broken = body.Broken.transform;
            _pieces = new Transform[broken.childCount];
            _restPositions = new Vector3[_pieces.Length];
            _restRotations = new Quaternion[_pieces.Length];
            _velocities = new Vector3[_pieces.Length];
            _spins = new Vector3[_pieces.Length];
            var random = new System.Random(StableHash(body.name));
            for (int i = 0; i < _pieces.Length; i++)
            {
                _pieces[i] = broken.GetChild(i);
                _restPositions[i] = _pieces[i].localPosition;
                _restRotations[i] = _pieces[i].localRotation;

                // Outward from the box's center, and up, so it bursts rather than slumps.
                Vector3 outward = _restPositions[i] - new Vector3(0f, 0.75f, 0f);
                outward.y = Mathf.Max(0.2f, outward.y);
                _velocities[i] = outward.normalized * (3f + (float)random.NextDouble() * 2f) + Vector3.up * 3f;
                _spins[i] = new Vector3((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 720f;
            }
        }

        // string.GetHashCode isn't guaranteed to match across runtimes, and each box should break the same way everywhere.
        static int StableHash(string text)
        {
            unchecked
            {
                int hash = (int)2166136261;
                foreach (char c in text)
                    hash = (hash ^ c) * 16777619;
                return hash;
            }
        }

        public void ShowIntact(float scale = 1f, float shake = 0f)
        {
            _body.Intact.SetActive(true);
            _body.Broken.SetActive(false);
            Transform intact = _body.Intact.transform;
            intact.localScale = Vector3.one * scale;
            intact.localPosition = _intactPosition + new Vector3(Mathf.Sin(Time.time * 70f), 0f, Mathf.Cos(Time.time * 63f)) * (0.05f * shake);
        }

        /// <summary>The pieces after <paramref name="seconds"/> of flight, shrinking away towards the end of <paramref name="duration"/>.</summary>
        public void ShowBroken(float seconds, float duration)
        {
            _body.Intact.SetActive(false);
            _body.Broken.SetActive(true);
            float shrink = Mathf.Clamp01(1f - (seconds - duration * 0.5f) / (duration * 0.5f));
            for (int i = 0; i < _pieces.Length; i++)
            {
                Vector3 position = _restPositions[i] + _velocities[i] * seconds + Vector3.up * (0.5f * Gravity * seconds * seconds);
                position.y = Mathf.Max(0.05f, position.y);
                _pieces[i].localPosition = position;
                _pieces[i].localRotation = _restRotations[i] * Quaternion.Euler(_spins[i] * Mathf.Min(seconds, 0.8f));
                _pieces[i].localScale = Vector3.one * shrink;
            }
        }

        public void Reset()
        {
            for (int i = 0; i < _pieces.Length; i++)
            {
                _pieces[i].localPosition = _restPositions[i];
                _pieces[i].localRotation = _restRotations[i];
                _pieces[i].localScale = Vector3.one;
            }
        }
    }
}
