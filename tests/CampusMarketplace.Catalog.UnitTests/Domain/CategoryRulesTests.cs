using CampusMarketplace.Catalog.Domain.Services;

namespace CampusMarketplace.Catalog.UnitTests.Domain
{
    public class CategoryRulesTests
    {
        [Theory]
        [InlineData("School Supplies", "school-supplies")]
        [InlineData("  Lab -- Kits  ", "lab-kits")]
        [InlineData("Books & Notes!", "books-notes")]
        [InlineData("A&B", "a-b")]
        [InlineData("!!Lab Kits!!", "lab-kits")]
        [InlineData("Lab     Kits", "lab-kits")]
        [InlineData("Café Supplies", "caf-supplies")]
        [InlineData("Électronique", "lectronique")]
        [InlineData("Room 101", "room-101")]
        [InlineData("!!!", "")]
        public void GenerateSlug_VariousNames_ProducesLowercaseHyphenatedAsciiSlug(string name, string expected)
        {
            Assert.Equal(expected, CategoryRules.GenerateSlug(name));
        }

        [Fact]
        public void Validate_ValidNameAndDescription_DoesNotThrow()
        {
            CategoryRules.Validate("Books", "Textbooks and novels");
        }

        [Fact]
        public void Validate_NullDescription_DoesNotThrow()
        {
            CategoryRules.Validate("Books", null);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void Validate_MissingName_Throws(string name)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate(name, null));

            Assert.Equal("Name is required.", exception.Message);
        }

        [Fact]
        public void Validate_SingleCharacterName_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate("a", null));

            Assert.Equal("Name must be between 2 and 50 characters.", exception.Message);
        }

        [Fact]
        public void Validate_TwoCharacterName_DoesNotThrow()
        {
            CategoryRules.Validate("ab", null);
        }

        [Fact]
        public void Validate_FiftyCharacterName_DoesNotThrow()
        {
            CategoryRules.Validate(new string('a', 50), null);
        }

        [Fact]
        public void Validate_FiftyOneCharacterName_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate(new string('a', 51), null));

            Assert.Equal("Name must be between 2 and 50 characters.", exception.Message);
        }

        [Fact]
        public void Validate_PaddedNameWithinLimit_MeasuresTrimmedLength()
        {
            CategoryRules.Validate("  " + new string('a', 50) + "  ", null);
        }

        [Fact]
        public void Validate_Description250Characters_DoesNotThrow()
        {
            CategoryRules.Validate("Books", new string('d', 250));
        }

        [Fact]
        public void Validate_Description251Characters_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate("Books", new string('d', 251)));

            Assert.Equal("Description cannot exceed 250 characters.", exception.Message);
        }

        [Fact]
        public void Validate_NameWithoutLettersOrDigits_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate("!!!", null));

            Assert.Equal("Name must contain at least one letter or digit.", exception.Message);
        }

        [Fact]
        public void Validate_NameOnlyAccentedLetters_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => CategoryRules.Validate("éé", null));

            Assert.Equal("Name must contain at least one letter or digit.", exception.Message);
        }
    }
}
