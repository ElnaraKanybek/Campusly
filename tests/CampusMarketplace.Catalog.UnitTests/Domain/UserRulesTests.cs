using CampusMarketplace.Catalog.Domain.Services;

namespace CampusMarketplace.Catalog.UnitTests.Domain
{
    public class UserRulesTests
    {
        [Fact]
        public void ValidateProfile_ValidInput_DoesNotThrow()
        {
            UserRules.ValidateProfile("Ada", "Lovelace", "Main", "514-555-0100", "Hello");
        }

        [Fact]
        public void ValidateProfile_NullOptionalFields_DoesNotThrow()
        {
            UserRules.ValidateProfile("Ada", "Lovelace", "Main", null, null);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateProfile_BlankFirstName_Throws(string firstName)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile(firstName, "L", "C", null, null));

            Assert.Equal("First name is required and cannot exceed 50 characters.", exception.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateProfile_BlankLastName_Throws(string lastName)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile("F", lastName, "C", null, null));

            Assert.Equal("Last name is required and cannot exceed 50 characters.", exception.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateProfile_BlankCampus_Throws(string campus)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile("F", "L", campus, null, null));

            Assert.Equal("Campus is required and cannot exceed 50 characters.", exception.Message);
        }

        [Fact]
        public void ValidateProfile_FiftyCharacterNames_DoesNotThrow()
        {
            var fifty = new string('a', 50);

            UserRules.ValidateProfile(fifty, fifty, fifty, null, null);
        }

        [Fact]
        public void ValidateProfile_FirstNameOver50_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile(new string('a', 51), "L", "C", null, null));
        }

        [Fact]
        public void ValidateProfile_LastNameOver50_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile("F", new string('a', 51), "C", null, null));
        }

        [Fact]
        public void ValidateProfile_CampusOver50_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile("F", "L", new string('a', 51), null, null));
        }

        [Fact]
        public void ValidateProfile_Phone20Characters_DoesNotThrow()
        {
            UserRules.ValidateProfile("F", "L", "C", new string('1', 20), null);
        }

        [Fact]
        public void ValidateProfile_Phone21Characters_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile("F", "L", "C", new string('1', 21), null));

            Assert.Equal("Phone number cannot exceed 20 characters.", exception.Message);
        }

        [Fact]
        public void ValidateProfile_Bio500Characters_DoesNotThrow()
        {
            UserRules.ValidateProfile("F", "L", "C", null, new string('b', 500));
        }

        [Fact]
        public void ValidateProfile_Bio501Characters_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateProfile("F", "L", "C", null, new string('b', 501)));

            Assert.Equal("Bio cannot exceed 500 characters.", exception.Message);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void ValidateEmail_Empty_Throws(string email)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateEmail(email));

            Assert.Equal("Email is required and cannot exceed 256 characters.", exception.Message);
        }

        [Fact]
        public void ValidateEmail_Over256Characters_Throws()
        {
            var email = new string('a', 251) + "@x.com";

            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateEmail(email));

            Assert.Equal("Email is required and cannot exceed 256 characters.", exception.Message);
        }

        [Theory]
        [InlineData("not-an-email")]
        [InlineData("a@")]
        [InlineData("@b.com")]
        public void ValidateEmail_InvalidFormat_Throws(string email)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => UserRules.ValidateEmail(email));

            Assert.Equal("Email is not a valid email address.", exception.Message);
        }

        [Fact]
        public void ValidateEmail_ValidEmail_DoesNotThrow()
        {
            UserRules.ValidateEmail("student@campus.ca");
        }

        [Fact]
        public void NormalizeEmail_MixedCaseWithWhitespace_TrimsAndLowerCases()
        {
            Assert.Equal("student@campus.ca", UserRules.NormalizeEmail("  Student@Campus.CA "));
        }
    }
}
