using System;
using GoldTon.Deposits;
using UnityEngine;

namespace GoldTon.World
{
    /// <summary>
    /// Stage 2 pilot particle feedback: dust bursts when ore is taken and golden sparkles when gold is credited.
    /// </summary>
    public sealed class StageFx : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private Camera _camera;
        [SerializeField] private ParticleSystem _digBurst;
        [SerializeField] private ParticleSystem _goldBurst;
        [SerializeField] private DepositView[] _deposits = Array.Empty<DepositView>();

        private bool _isSubscribed;

        public void Configure(GameSession session, Camera playerCamera, ParticleSystem digBurst, ParticleSystem goldBurst, DepositView[] deposits)
        {
            _session = session;
            _camera = playerCamera;
            _digBurst = digBurst;
            _goldBurst = goldBurst;
            _deposits = deposits ?? Array.Empty<DepositView>();
        }

        private void OnEnable()
        {
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void Subscribe()
        {
            if (_session == null || _isSubscribed)
            {
                return;
            }

            _session.CellChanged += OnCellChanged;
            _session.GoldCredited += OnGoldCredited;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (_session == null || !_isSubscribed)
            {
                return;
            }

            _session.CellChanged -= OnCellChanged;
            _session.GoldCredited -= OnGoldCredited;
            _isSubscribed = false;
        }

        private void OnCellChanged(int depositIndex, int cellIndex)
        {
            if (_digBurst == null || depositIndex < 0 || depositIndex >= _deposits.Length)
            {
                return;
            }

            DepositView deposit = _deposits[depositIndex];
            if (deposit == null)
            {
                return;
            }

            Vector3 world = deposit.GetCellWorldPosition(cellIndex);
            // Dust takes the colour of the rock in the dug slot (sand, gravel, clay, dense gravel, vein...).
            if (_session != null && cellIndex >= 0 && cellIndex < _session.DepositGrids[depositIndex].CellCount)
            {
                DepositMaterial material = _session.GetCell(depositIndex, cellIndex).Material;
                var main = _digBurst.main;
                switch (material)
                {
                    case DepositMaterial.Clay:
                        main.startColor = new Color(0.72f, 0.5f, 0.38f, 0.95f);
                        break;
                    case DepositMaterial.DenseGravel:
                        main.startColor = new Color(0.48f, 0.53f, 0.56f, 0.95f);
                        break;
                    case DepositMaterial.GoldVein:
                        main.startColor = new Color(1f, 0.82f, 0.4f, 0.95f);
                        break;
                    case DepositMaterial.Gravel:
                        main.startColor = new Color(0.68f, 0.62f, 0.52f, 0.95f);
                        break;
                    case DepositMaterial.Pebbles:
                        main.startColor = new Color(0.62f, 0.66f, 0.68f, 0.95f);
                        break;
                    default:
                        main.startColor = new Color(0.86f, 0.76f, 0.55f, 0.95f);
                        break;
                }
            }

            _digBurst.transform.position = world + Vector3.up * 0.15f;
            _digBurst.Play();
        }

        private void OnGoldCredited(long goldDg)
        {
            if (_goldBurst == null || _camera == null)
            {
                return;
            }

            Transform cam = _camera.transform;
            _goldBurst.transform.position = cam.position + (cam.forward * 1.5f) - (cam.up * 0.1f) - (cam.right * 0.04f);
            _goldBurst.Play();
        }
    }
}
