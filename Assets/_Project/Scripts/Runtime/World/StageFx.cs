using UnityEngine;

namespace GoldTon.World
{
    /// <summary>Particle feedback of the mountain: rock dust in the colour of the struck stratum, gold sparks, explosion smoke.</summary>
    public sealed class StageFx : MonoBehaviour
    {
        [SerializeField] private ParticleSystem _digBurst;
        [SerializeField] private ParticleSystem _goldBurst;
        [SerializeField] private ParticleSystem _bigBurst;

        public void Configure(ParticleSystem digBurst, ParticleSystem goldBurst, ParticleSystem bigBurst)
        {
            _digBurst = digBurst;
            _goldBurst = goldBurst;
            _bigBurst = bigBurst;
        }

        public static Color MaterialColor(int material)
        {
            switch ((RockMaterial)material)
            {
                case RockMaterial.Sandstone: return new Color(0.82f, 0.7f, 0.42f, 0.95f);
                case RockMaterial.Clay: return new Color(0.72f, 0.45f, 0.34f, 0.95f);
                case RockMaterial.Shale: return new Color(0.42f, 0.47f, 0.52f, 0.95f);
                case RockMaterial.Granite: return new Color(0.66f, 0.67f, 0.68f, 0.95f);
                case RockMaterial.Basalt: return new Color(0.3f, 0.32f, 0.35f, 0.95f);
                case RockMaterial.GoldVein: return new Color(1f, 0.82f, 0.36f, 0.95f);
                case RockMaterial.Crystal: return new Color(0.55f, 0.9f, 1f, 0.95f);
                case RockMaterial.HeartGold: return new Color(1f, 0.88f, 0.45f, 0.95f);
                default: return new Color(0.52f, 0.4f, 0.28f, 0.95f);
            }
        }

        public void PlayDig(Vector3 position, int material, float strength = 1f)
        {
            if (_digBurst == null)
            {
                return;
            }

            var main = _digBurst.main;
            main.startColor = MaterialColor(material);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f * strength, 0.2f * strength);
            _digBurst.transform.position = position;
            _digBurst.Play();
        }

        public void PlayGold(Vector3 position)
        {
            if (_goldBurst == null)
            {
                return;
            }

            _goldBurst.transform.position = position;
            _goldBurst.Play();
        }

        public void PlayExplosion(Vector3 position)
        {
            if (_bigBurst == null)
            {
                return;
            }

            _bigBurst.transform.position = position;
            _bigBurst.Play();
            PlayDig(position, (int)RockMaterial.Shale, 3.4f);
        }
    }
}
