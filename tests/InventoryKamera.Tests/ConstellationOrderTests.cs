using Xunit;

namespace InventoryKamera.Tests
{
    public class ConstellationOrderTests
    {
        private static readonly string[] Ayaka = { "Kamisato Art: Kabuki", "Kamisato Art: Hyouka", "Kamisato Art: Senho" };
        private static readonly string[] Sandrone = { "Formule Phenomenale: Self-Evident Proposition", "Formule Phenomenale: Differential Analysis" };

        [Fact]
        public void GetLeveledTalent_IdentifiesTheTalent()
        {
            Assert.Equal("burst", DatabaseManager.GetLeveledTalent("Increases the Level of Kamisato Art: Soumetsu by 3.", Ayaka));
            Assert.Equal("skill", DatabaseManager.GetLeveledTalent("Increases the Level of Kamisato Art: Hyouka by 3.", Ayaka));
            Assert.Equal("auto", DatabaseManager.GetLeveledTalent("Increases the Level of Formule Phenomenale: Self-Evident Proposition by 3.", Sandrone));
            Assert.Equal("auto", DatabaseManager.GetLeveledTalent("Increases the Level of Normal Attack: Arrow by 3.", Ayaka));
        }
    }
}
