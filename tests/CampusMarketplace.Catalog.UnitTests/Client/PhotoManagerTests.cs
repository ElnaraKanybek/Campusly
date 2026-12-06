using System.Net;
using System.Text;
using CampusMarketplace.Client.Api;
using CampusMarketplace.Client.Models;
using CampusMarketplace.Client.Pages.Listings;
using CampusMarketplace.Client.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace CampusMarketplace.Catalog.UnitTests.Client
{
    public class PhotoManagerTests
    {
        private static readonly Guid ListingId = Guid.NewGuid();
        private static readonly MediaLimits Limits = new(8, 5 * 1024 * 1024, ["image/jpeg", "image/png", "image/webp"]);

        private readonly IMediaApi media = Substitute.For<IMediaApi>();

        private EditModel NewEdit()
        {
            return new EditModel(Substitute.For<IListingsApi>(), Substitute.For<IAvailabilityApi>(), media, new ApiLocation("http://api.test/"), Limits) { Id = ListingId };
        }

        private static MediaItem Item(Guid? id = null, int order = 1, string name = "textbook.jpg")
        {
            var itemId = id ?? Guid.NewGuid();
            return new MediaItem(itemId, ListingId, name, "image/jpeg", 100, order, DateTime.UtcNow, $"/api/media/{itemId}/content");
        }

        private static ApiResult<T> Result<T>(HttpStatusCode status, T? value = default, string? error = null)
        {
            return new ApiResult<T>(status, value, error);
        }

        private static IFormFile File(string name = "textbook.jpg", string type = "image/jpeg", int length = 10)
        {
            return new FormFile(new MemoryStream(new byte[length]), 0, length, "file", name) { Headers = new HeaderDictionary(), ContentType = type };
        }

        private static JsonResult Json(IActionResult result) => Assert.IsType<JsonResult>(result);

        private static string ErrorOf(JsonResult json) => json.Value!.GetType().GetProperty("error")!.GetValue(json.Value)!.ToString()!;

        // Upload

        [Fact]
        public async Task Upload_Success_ReturnsThePhotoWithAnApiAddress()
        {
            var item = Item();
            media.Upload(ListingId, "textbook.jpg", "image/jpeg", Arg.Any<Stream>()).Returns(Result(HttpStatusCode.Created, item));

            var json = Json(await NewEdit().OnPostUpload(File()));

            Assert.Null(json.StatusCode);
            var photo = json.Value!.GetType().GetProperty("item")!.GetValue(json.Value) as PhotoView;
            Assert.Equal(item.Id, photo!.Id);
            Assert.Equal($"http://api.test/api/media/{item.Id}/content", photo.Url);
        }

        [Fact]
        public async Task Upload_NoFile_Is400AndNeverCallsTheApi()
        {
            var json = Json(await NewEdit().OnPostUpload(null));

            Assert.Equal(400, json.StatusCode);
            await media.DidNotReceiveWithAnyArgs().Upload(default, default!, default!, default!);
        }

        [Fact]
        public async Task Upload_EmptyFile_Is400()
        {
            Assert.Equal(400, Json(await NewEdit().OnPostUpload(File(length: 0))).StatusCode);
        }

        [Fact]
        public async Task Upload_ApiRejects_ShowsTheApisOwnMessage()
        {
            media.Upload(default, default!, default!, default!).ReturnsForAnyArgs(Result<MediaItem>(HttpStatusCode.BadRequest, null, "A listing can have at most 8 images."));

            var json = Json(await NewEdit().OnPostUpload(File()));

            Assert.Equal(400, json.StatusCode);
            Assert.Equal("A listing can have at most 8 images.", ErrorOf(json));
        }

        [Fact]
        public async Task Upload_NotTheSeller_Is403WithANotYourListingMessage()
        {
            media.Upload(default, default!, default!, default!).ReturnsForAnyArgs(Result<MediaItem>(HttpStatusCode.Forbidden, null, "internal detail"));

            var json = Json(await NewEdit().OnPostUpload(File()));

            Assert.Equal(403, json.StatusCode);
            Assert.Contains("not your listing", ErrorOf(json));
            Assert.DoesNotContain("internal detail", ErrorOf(json));
        }

        [Fact]
        public async Task Upload_UnknownListing_Is404()
        {
            media.Upload(default, default!, default!, default!).ReturnsForAnyArgs(Result<MediaItem>(HttpStatusCode.NotFound));

            Assert.Equal(404, Json(await NewEdit().OnPostUpload(File())).StatusCode);
        }

        [Fact]
        public async Task Upload_TokenRejected_Is401WithASignInUrlBackToThisPage()
        {
            media.Upload(default, default!, default!, default!).ReturnsForAnyArgs(_ => Task.FromException<ApiResult<MediaItem>>(new ApiUnauthorizedException()));

            var json = Json(await NewEdit().OnPostUpload(File()));

            Assert.Equal(401, json.StatusCode);
            var url = json.Value!.GetType().GetProperty("signInUrl")!.GetValue(json.Value)!.ToString()!;
            Assert.StartsWith("/signin?returnUrl=", url);
            Assert.Contains(Uri.EscapeDataString($"/listings/{ListingId}/edit"), url);
        }

        [Fact]
        public async Task Upload_ApiUnreachable_Is503()
        {
            media.Upload(default, default!, default!, default!).ReturnsForAnyArgs(ApiResult<MediaItem>.Unreachable());

            Assert.Equal(503, Json(await NewEdit().OnPostUpload(File())).StatusCode);
        }

        [Fact]
        public async Task Upload_UnexpectedStatus_Is500WithAGenericMessage()
        {
            media.Upload(default, default!, default!, default!).ReturnsForAnyArgs(Result<MediaItem>(HttpStatusCode.InternalServerError, null, "stack trace"));

            var json = Json(await NewEdit().OnPostUpload(File()));

            Assert.Equal(500, json.StatusCode);
            Assert.DoesNotContain("stack trace", ErrorOf(json));
        }

        // Reorder

        [Fact]
        public async Task Reorder_SendsEveryIdOnceInTheGivenOrder()
        {
            var a = Item(order: 1);
            var b = Item(order: 2);
            media.Reorder(ListingId, Arg.Any<IEnumerable<Guid>>()).Returns(Result(HttpStatusCode.OK, new List<MediaItem> { b, a }));

            var json = Json(await NewEdit().OnPostReorder(new ReorderBody([b.Id, a.Id])));

            Assert.Null(json.StatusCode);
            await media.Received(1).Reorder(ListingId, Arg.Is<IEnumerable<Guid>>(ids => ids.SequenceEqual(new[] { b.Id, a.Id })));
        }

        [Theory]
        [InlineData(400, 400)]
        [InlineData(403, 403)]
        [InlineData(404, 404)]
        public async Task Reorder_ApiRefuses_PassesTheStatusOn(int apiStatus, int expected)
        {
            media.Reorder(default, default!).ReturnsForAnyArgs(Result<List<MediaItem>>((HttpStatusCode)apiStatus, null, "nope"));

            Assert.Equal(expected, Json(await NewEdit().OnPostReorder(new ReorderBody([Guid.NewGuid()]))).StatusCode);
        }

        [Fact]
        public async Task Reorder_TokenRejected_Is401()
        {
            media.Reorder(default, default!).ReturnsForAnyArgs(_ => Task.FromException<ApiResult<List<MediaItem>>>(new ApiUnauthorizedException()));

            Assert.Equal(401, Json(await NewEdit().OnPostReorder(new ReorderBody([]))).StatusCode);
        }

        [Fact]
        public async Task Reorder_MissingBody_Is400AndNeverCallsTheApi()
        {
            Assert.Equal(400, Json(await NewEdit().OnPostReorder(null)).StatusCode);
            Assert.Equal(400, Json(await NewEdit().OnPostReorder(new ReorderBody(null!))).StatusCode);
            await media.DidNotReceiveWithAnyArgs().Reorder(default, default!);
        }

        // Delete

        [Fact]
        public async Task Delete_Success_CallsTheApiWithThePhotoId()
        {
            var id = Guid.NewGuid();
            media.Delete(id).Returns(Result<object>(HttpStatusCode.NoContent));

            var json = Json(await NewEdit().OnPostDelete(id));

            Assert.Null(json.StatusCode);
            await media.Received(1).Delete(id);
        }

        [Fact]
        public async Task Delete_PhotoAlreadyGone_CountsAsDeleted()
        {
            media.Delete(default).ReturnsForAnyArgs(Result<object>(HttpStatusCode.NotFound));

            Assert.Null(Json(await NewEdit().OnPostDelete(Guid.NewGuid())).StatusCode);
        }

        [Fact]
        public async Task Delete_NotTheSeller_Is403()
        {
            media.Delete(default).ReturnsForAnyArgs(Result<object>(HttpStatusCode.Forbidden));

            Assert.Equal(403, Json(await NewEdit().OnPostDelete(Guid.NewGuid())).StatusCode);
        }

        [Fact]
        public async Task Delete_TokenRejected_Is401()
        {
            media.Delete(default).ReturnsForAnyArgs(_ => Task.FromException<ApiResult<object>>(new ApiUnauthorizedException()));

            Assert.Equal(401, Json(await NewEdit().OnPostDelete(Guid.NewGuid())).StatusCode);
        }

        // Edit page

        [Fact]
        public async Task OnGet_ShowsThePhotosInDisplayOrder()
        {
            var listings = Substitute.For<IListingsApi>();
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, new ListingItem(ListingId, "Calculus", "x", 45m, "Good", 3, Guid.NewGuid(), "Downtown", DateTime.UtcNow, DateTime.UtcNow)));
            var second = Item(order: 2, name: "second.jpg");
            var first = Item(order: 1, name: "first.jpg");
            media.GetByListing(ListingId).Returns(Result(HttpStatusCode.OK, new List<MediaItem> { second, first }));
            var availability = Substitute.For<IAvailabilityApi>();
            availability.GetBatch(Arg.Any<IEnumerable<Guid>>()).Returns(Result(HttpStatusCode.OK, new List<AvailabilityItem>()));
            var page = new EditModel(listings, availability, media, new ApiLocation("http://api.test"), Limits) { Id = ListingId };

            await page.OnGet();

            Assert.Equal(["first.jpg", "second.jpg"], page.Photos.Select(p => p.Name));
        }

        [Fact]
        public async Task OnGet_PhotosCannotBeLoaded_FlagsItSoTheManagerStaysOff()
        {
            var listings = Substitute.For<IListingsApi>();
            listings.Get(ListingId).Returns(Result(HttpStatusCode.OK, new ListingItem(ListingId, "Calculus", "x", 45m, "Good", 3, Guid.NewGuid(), "Downtown", DateTime.UtcNow, DateTime.UtcNow)));
            media.GetByListing(ListingId).Returns(ApiResult<List<MediaItem>>.Unreachable());
            var availability = Substitute.For<IAvailabilityApi>();
            availability.GetBatch(Arg.Any<IEnumerable<Guid>>()).Returns(Result(HttpStatusCode.OK, new List<AvailabilityItem>()));
            var page = new EditModel(listings, availability, media, new ApiLocation("http://api.test"), Limits) { Id = ListingId };

            await page.OnGet();

            Assert.True(page.PhotosUnavailable);
            Assert.Empty(page.Photos);
        }

        [Fact]
        public async Task OnGet_TokenRejected_PropagatesSoThePipelineRedirectsToSignIn()
        {
            var listings = Substitute.For<IListingsApi>();
            listings.Get(ListingId).Returns<Task<ApiResult<ListingItem>>>(_ => throw new ApiUnauthorizedException());
            var page = new EditModel(listings, Substitute.For<IAvailabilityApi>(), media, new ApiLocation("http://api.test"), Limits) { Id = ListingId };

            await Assert.ThrowsAsync<ApiUnauthorizedException>(() => page.OnGet());
        }

        // The API call itself

        private sealed class CaptureHandler : HttpMessageHandler
        {
            public HttpRequestMessage? Request { get; private set; }
            public List<(string? Name, string? FileName, string? ContentType)> Parts { get; } = [];

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;

                // The form is disposed once the request completes, so the parts are read while it is in flight.
                foreach (var part in (MultipartFormDataContent)request.Content!)
                {
                    Parts.Add((part.Headers.ContentDisposition!.Name!.Trim((char)34), part.Headers.ContentDisposition.FileName!.Trim((char)34), part.Headers.ContentType?.MediaType));
                }

                return new HttpResponseMessage(HttpStatusCode.Created)
                {
                    Content = new StringContent($$"""{"id":"{{Guid.NewGuid()}}","listingId":"{{ListingId}}","originalFileName":"a.jpg","contentType":"image/jpeg","sizeBytes":3,"displayOrder":1,"uploadedAt":"2026-11-05T00:00:00Z","contentUrl":"/x"}""", Encoding.UTF8, "application/json")
                };
            }
        }

        [Fact]
        public async Task MediaApiUpload_SendsOnlyAFilePart_AndNoUploaderId()
        {
            var capture = new CaptureHandler();
            var api = new MediaApi(new ApiClient(new HttpClient(capture) { BaseAddress = new Uri("http://api.test/") }));

            var result = await api.Upload(ListingId, "a.jpg", "image/jpeg", new MemoryStream([1, 2, 3]));

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpMethod.Post, capture.Request!.Method);
            Assert.Equal($"/api/media/listings/{ListingId}", capture.Request.RequestUri!.AbsolutePath);
            var part = Assert.Single(capture.Parts);
            Assert.Equal(("file", "a.jpg", "image/jpeg"), part);
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public HttpRequestMessage? Request { get; private set; }
            public string? Body { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
                return request.Method == HttpMethod.Delete
                    ? new HttpResponseMessage(HttpStatusCode.NoContent)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]", Encoding.UTF8, "application/json") };
            }
        }

        [Fact]
        public async Task MediaApiReorder_PutsEveryIdOnceInTheGivenOrder()
        {
            var recording = new RecordingHandler();
            var api = new MediaApi(new ApiClient(new HttpClient(recording) { BaseAddress = new Uri("http://api.test/") }));
            var first = Guid.NewGuid();
            var second = Guid.NewGuid();

            var result = await api.Reorder(ListingId, [second, first]);

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpMethod.Put, recording.Request!.Method);
            Assert.Equal($"/api/media/listings/{ListingId}/order", recording.Request.RequestUri!.AbsolutePath);
            using var body = System.Text.Json.JsonDocument.Parse(recording.Body!);
            Assert.Equal([second.ToString(), first.ToString()], body.RootElement.GetProperty("orderedIds").EnumerateArray().Select(e => e.GetString()));
        }

        [Fact]
        public async Task MediaApiDelete_SendsDeleteForThePhoto()
        {
            var recording = new RecordingHandler();
            var api = new MediaApi(new ApiClient(new HttpClient(recording) { BaseAddress = new Uri("http://api.test/") }));
            var id = Guid.NewGuid();

            var result = await api.Delete(id);

            Assert.True(result.IsSuccess);
            Assert.Equal(HttpMethod.Delete, recording.Request!.Method);
            Assert.Equal($"/api/media/{id}", recording.Request.RequestUri!.AbsolutePath);
        }
    }
}
