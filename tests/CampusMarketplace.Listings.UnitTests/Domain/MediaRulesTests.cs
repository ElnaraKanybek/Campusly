using CampusMarketplace.Listings.Domain.Services;

namespace CampusMarketplace.Listings.UnitTests.Domain
{
    public class MediaRulesTests
    {
        private static readonly string[] Configured = ["image/jpeg", "image/png", "image/webp"];

        [Theory]
        [InlineData("image/jpeg", "image/jpeg")]
        [InlineData("IMAGE/PNG", "image/png")]
        [InlineData(" image/webp ; charset=binary", "image/webp")]
        [InlineData(null, "")]
        public void NormalizeContentType_StripsParametersAndCasing(string? input, string expected)
        {
            Assert.Equal(expected, MediaRules.NormalizeContentType(input));
        }

        [Theory]
        [InlineData("image/jpeg", ".jpg")]
        [InlineData("image/png", ".png")]
        [InlineData("image/webp", ".webp")]
        public void ExtensionFor_AllowedType_ReturnsExtension(string contentType, string expected)
        {
            Assert.Equal(expected, MediaRules.ExtensionFor(contentType));
        }

        [Fact]
        public void ExtensionFor_UnknownType_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => MediaRules.ExtensionFor("image/gif"));
        }

        [Theory]
        [InlineData("image/jpeg")]
        [InlineData("image/png")]
        [InlineData("image/webp")]
        public void ValidateContentType_AllowedAndConfigured_DoesNotThrow(string contentType)
        {
            MediaRules.ValidateContentType(contentType, Configured);
        }

        [Theory]
        [InlineData("image/gif")]
        [InlineData("application/pdf")]
        [InlineData("text/html")]
        [InlineData("")]
        public void ValidateContentType_NotAllowed_ThrowsListingAllowedTypes(string contentType)
        {
            var exception = Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateContentType(contentType, Configured));

            Assert.Equal($"Content type '{contentType}' is not allowed. Allowed: image/jpeg, image/png, image/webp.", exception.Message);
        }

        [Fact]
        public void ValidateContentType_BuiltInButNotConfigured_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateContentType("image/webp", ["image/jpeg", "image/png"]));
        }

        [Fact]
        public void ValidateContentType_ConfiguredButUnknown_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateContentType("image/gif", ["image/gif"]));
        }

        [Theory]
        [InlineData("image/jpeg", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, true)]
        [InlineData("image/jpeg", new byte[] { 0xFF, 0xD8 }, false)]
        [InlineData("image/jpeg", new byte[] { 0x89, 0x50, 0x4E, 0x47 }, false)]
        [InlineData("image/png", new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A }, true)]
        [InlineData("image/png", new byte[] { 0xFF, 0xD8, 0xFF }, false)]
        [InlineData("image/gif", new byte[] { 0x47, 0x49, 0x46, 0x38 }, false)]
        [InlineData("image/jpeg", new byte[0], false)]
        public void MatchesSignature_ChecksTheLeadingBytes(string contentType, byte[] header, bool expected)
        {
            Assert.Equal(expected, MediaRules.MatchesSignature(contentType, header));
        }

        [Fact]
        public void MatchesSignature_WebpWithRiffAndWebpMarkers_Matches()
        {
            var header = "RIFF"u8.ToArray().Concat(new byte[] { 1, 2, 3, 4 }).Concat("WEBP"u8.ToArray()).ToArray();

            Assert.True(MediaRules.MatchesSignature("image/webp", header));
        }

        [Fact]
        public void MatchesSignature_RiffThatIsNotWebp_DoesNotMatch()
        {
            var header = "RIFF"u8.ToArray().Concat(new byte[] { 1, 2, 3, 4 }).Concat("WAVE"u8.ToArray()).ToArray();

            Assert.False(MediaRules.MatchesSignature("image/webp", header));
        }

        [Fact]
        public void MatchesSignature_WebpHeaderTooShort_DoesNotMatch()
        {
            Assert.False(MediaRules.MatchesSignature("image/webp", "RIFF"u8));
        }

        [Fact]
        public void ValidateSize_EmptyFile_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateSize(0, 5_242_880));

            Assert.Equal("The file is empty.", exception.Message);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5_242_880)]
        public void ValidateSize_UpToTheLimit_DoesNotThrow(long length)
        {
            MediaRules.ValidateSize(length, 5_242_880);
        }

        [Fact]
        public void ValidateSize_OneByteOverTheLimit_Throws()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateSize(5_242_881, 5_242_880));

            Assert.Equal("The file exceeds the maximum size of 5242880 bytes.", exception.Message);
        }

        [Fact]
        public void ValidateOrder_EachImageOnce_DoesNotThrow()
        {
            var ids = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

            MediaRules.ValidateOrder(ids, [ids[2], ids[0], ids[1]]);
        }

        [Fact]
        public void ValidateOrder_NoImagesAndNoOrder_DoesNotThrow()
        {
            MediaRules.ValidateOrder([], []);
        }

        [Fact]
        public void ValidateOrder_MissingImage_Throws()
        {
            var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };

            Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateOrder(ids, [ids[0]]));
        }

        [Fact]
        public void ValidateOrder_DuplicateImage_Throws()
        {
            var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };

            Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateOrder(ids, [ids[0], ids[0]]));
        }

        [Fact]
        public void ValidateOrder_ForeignImage_Throws()
        {
            var ids = new[] { Guid.NewGuid(), Guid.NewGuid() };

            Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateOrder(ids, [ids[0], Guid.NewGuid()]));
        }

        [Fact]
        public void ValidateOrder_NullOrder_ThrowsWhenImagesExist()
        {
            Assert.Throws<InvalidOperationException>(() => MediaRules.ValidateOrder([Guid.NewGuid()], null));
        }

        [Theory]
        [InlineData("textbook.jpg", "textbook.jpg")]
        [InlineData("C:\\Users\\riley\\photo.png", "photo.png")]
        [InlineData("../../etc/passwd", "passwd")]
        [InlineData("  spaced.webp  ", "spaced.webp")]
        [InlineData("", "upload")]
        [InlineData(null, "upload")]
        [InlineData("folder/", "upload")]
        public void OriginalName_KeepsOnlyTheLastSegment(string? input, string expected)
        {
            Assert.Equal(expected, MediaRules.OriginalName(input));
        }

        [Fact]
        public void OriginalName_LongerThan255_IsTruncated()
        {
            Assert.Equal(255, MediaRules.OriginalName(new string('a', 400) + ".jpg").Length);
        }
    }
}
