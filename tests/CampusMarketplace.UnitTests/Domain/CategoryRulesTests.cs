using CampusMarketplace.Domain.Services;

namespace CampusMarketplace.UnitTests.Domain
{
    public class CategoryRulesTests
    {
        [Theory]
        [InlineData("School Supplies", "school-supplies")]
        [InlineData("  Lab -- Kits  ", "lab-kits")]
        [InlineData("Books & Notes!", "books-notes")]
        public void GenerateSlug_VariousNames_ProducesLowercaseHyphenatedSlug(string name, string expected)
        {
            Assert.Equal(expected, CategoryRules.GenerateSlug(name));
        }

        [Fact]
        public void Validate_NameWithoutLettersOrDigits_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate("!!!", null));

            Assert.Equal("Name must contain at least one letter or digit.", exception.Message);
        }
    }
}
