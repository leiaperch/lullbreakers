using NUnit.Framework;
using UnityEngine;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Fichiers de la chanson de Mend sous Resources/Loops.</summary>
    public class SongAssetsTests
    {
        [Test]
        public void EveryPlayableSectionHasAClipOfAboutTenSeconds()
        {
            foreach (string section in SongNames.Playable())
            {
                var clip = Resources.Load<AudioClip>("Loops/" + SongNames.LoopName(section));
                Assert.IsNotNull(clip, section);
                Assert.That(clip.length, Is.InRange(9f, 12f), section);
            }
        }

        [Test]
        public void TheUnplayedSectionsAreNotShipped()
        {
            Assert.IsNull(Resources.Load<AudioClip>("Loops/" + SongNames.LoopName("final_1")));
            Assert.IsNull(Resources.Load<AudioClip>("Loops/" + SongNames.LoopName("outro")));
        }
    }
}
