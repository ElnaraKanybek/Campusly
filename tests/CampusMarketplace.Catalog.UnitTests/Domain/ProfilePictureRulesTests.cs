using CampusMarketplace.Catalog.Domain.Services;
using CampusMarketplace.TestSupport;

namespace CampusMarketplace.Catalog.UnitTests.Domain
{
    public class ProfilePictureRulesTests
    {
        private const long Max = 2 * 1024 * 1024;

        [Theory]
        [InlineData("image/jpeg")]
        [InlineData("image/png")]
        [InlineData("image/webp")]
        public void Validate_WellFormedImage_Passes(string contentType)
        {
            var exception = Record.Exception(() => ProfilePictureRules.Validate(contentType, Max, ImageFor(contentType)));

            Assert.Null(exception);
        }

        [Fact]
        public void Validate_ExactlyAtTheLimit_Passes()
        {
            var exception = Record.Exception(() => ProfilePictureRules.Validate("image/jpeg", Max, TestImages.Jpeg((int)Max)));

            Assert.Null(exception);
        }

        [Fact]
        public void Validate_OneByteOverTheLimit_IsRejected()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/jpeg", Max, TestImages.Jpeg((int)Max + 1)));

            Assert.Contains("maximum size", exception.Message);
        }

        [Fact]
        public void Validate_EmptyFile_IsRejected()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/png", Max, []));

            Assert.Equal("The file is empty.", exception.Message);
        }

        [Fact]
        public void Validate_TextClaimingToBeJpeg_IsRejected()
        {
            var exception = Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/jpeg", Max, TestImages.NotAnImage()));

            Assert.Equal("The file content is not a valid image/jpeg image.", exception.Message);
        }

        [Fact]
        public void Validate_PngBytesDeclaredAsJpeg_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/jpeg", Max, TestImages.Png()));
        }

        [Theory]
        [InlineData("image/gif")]
        [InlineData("image/svg+xml")]
        [InlineData("text/html")]
        public void Validate_UnsupportedType_IsRejected(string contentType)
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate(contentType, Max, TestImages.Jpeg()));
        }

        [Fact]
        public void Validate_JpegWithoutEndMarker_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/jpeg", Max, TestImages.TruncatedJpeg()));
        }

        [Fact]
        public void Validate_TruncatedPng_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/png", Max, TestImages.TruncatedPng()));
        }

        [Fact]
        public void Validate_PngWithZeroSize_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/png", Max, TestImages.ZeroSizePng()));
        }

        [Fact]
        public void Validate_WebpWhoseSizeFieldDisagreesWithTheFile_IsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/webp", Max, TestImages.WebpWithWrongRiffSize()));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(11)]
        public void Validate_FileShorterThanASignature_IsRejectedWithoutThrowingOutOfRange(int length)
        {
            Assert.Throws<InvalidOperationException>(() => ProfilePictureRules.Validate("image/webp", Max, new byte[length]));
        }

        private static byte[] ImageFor(string contentType)
        {
            return contentType switch
            {
                "image/jpeg" => TestImages.Jpeg(),
                "image/png" => TestImages.Png(),
                _ => TestImages.Webp()
            };
        }
    }
}
