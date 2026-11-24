using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Http;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Definitions;
using NzbDrone.Core.Indexers.Exceptions;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.IndexerTests.TorrentSyndikatTests
{
    [TestFixture]
    public class TorrentSyndikatFixture : CoreTest<TorrentSyndikat>
    {
        private List<HttpRequest> _requests;

        [SetUp]
        public void Setup()
        {
            _requests = new List<HttpRequest>();

            Subject.Definition = new IndexerDefinition
            {
                Name = "TorrentSyndikat",
                Settings = new TorrentSyndikatSettings
                {
                    BaseUrl = "https://torrent-syndikat.org/",
                    ApiKey = "someapikey"
                }
            };
        }

        private void GivenResponse(string content, HttpStatusCode statusCode = HttpStatusCode.OK, string contentType = "application/json")
        {
            Mocker.GetMock<IIndexerHttpClient>()
                .Setup(o => o.ExecuteProxiedAsync(It.Is<HttpRequest>(v => v.Method == HttpMethod.Get), Subject.Definition))
                .ReturnsAsync((HttpRequest r, IndexerDefinition _) =>
                {
                    _requests.Add(r);

                    return new HttpResponse(r, new HttpHeader { { "Content-Type", contentType } }, new CookieCollection(), content, 0, statusCode);
                });
        }

        private void GivenRecentFeed(string fileName = "recentfeed.json")
        {
            GivenResponse(ReadAllText($"Files/Indexers/TorrentSyndikat/{fileName}"));
        }

        private static ReleaseInfo GetRelease(IList<ReleaseInfo> releases, int id)
        {
            return releases.Single(r => r.Guid == $"https://torrent-syndikat.org/details.php?id={id}");
        }

        [Test]
        public async Task should_parse_recent_feed_from_TorrentSyndikat()
        {
            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            releases.Should().HaveCount(30);
            releases.First().Should().BeOfType<TorrentInfo>();

            var torrentInfo = GetRelease(releases, 3851097) as TorrentInfo;

            torrentInfo.Title.Should().Be("Spider-Man.Brand.New.Day.2026.German.DL.2160p.UHD.BluRay.x265-NEXUS");
            torrentInfo.DownloadProtocol.Should().Be(DownloadProtocol.Torrent);
            torrentInfo.DownloadUrl.Should().Be("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/download.php?id=3851097");
            torrentInfo.InfoUrl.Should().Be("https://torrent-syndikat.org/details.php?id=3851097");
            torrentInfo.CommentUrl.Should().BeNullOrEmpty();
            torrentInfo.Indexer.Should().Be(Subject.Definition.Name);
            torrentInfo.PublishDate.ToUniversalTime().Should().Be(new DateTime(2026, 11, 24, 20, 40, 14, DateTimeKind.Utc));
            torrentInfo.Size.Should().Be(34138685807);
            torrentInfo.Files.Should().Be(2);
            torrentInfo.Grabs.Should().Be(20);
            torrentInfo.InfoHash.Should().Be(null);
            torrentInfo.MagnetUrl.Should().Be(null);
            torrentInfo.Peers.Should().Be(20);
            torrentInfo.Seeders.Should().Be(20);
            torrentInfo.ImdbId.Should().Be(22084616);
            torrentInfo.TmdbId.Should().Be(969681);
            torrentInfo.TvdbId.Should().Be(0);
            torrentInfo.TvMazeId.Should().Be(0);
            torrentInfo.Year.Should().Be(2026);
            torrentInfo.Genres.Should().BeEquivalentTo("Action", "Adventure", "Fantasy", "Science Fiction");
            torrentInfo.IndexerFlags.Should().BeEmpty();
            torrentInfo.Description.Should().Contain("Product-Link: https://torrent-syndikat.org/product.php?pid=84271");
            torrentInfo.DownloadVolumeFactor.Should().Be(1);
            torrentInfo.UploadVolumeFactor.Should().Be(1);
            torrentInfo.MinimumRatio.Should().Be(1);
            torrentInfo.MinimumSeedTime.Should().Be(345600);
            torrentInfo.Languages.Should().BeEmpty();
            torrentInfo.Subs.Should().BeEmpty();
        }

        [Test]
        public async Task should_parse_series_release_from_TorrentSyndikat()
        {
            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            var torrentInfo = GetRelease(releases, 3851064) as TorrentInfo;

            torrentInfo.Title.Should().Be("The.Detective.Is.Already.Dead.S01E12.Die.drei.gleissenden.Jahre.die.ich.mit.dir.verbracht.habe.waren.GERMAN.ANiME.WEB.H264-GERTv");
            torrentInfo.PublishDate.ToUniversalTime().Should().Be(new DateTime(2026, 11, 24, 19, 44, 58, DateTimeKind.Utc));
            torrentInfo.Size.Should().Be(387803745);
            torrentInfo.Files.Should().Be(2);
            torrentInfo.Grabs.Should().Be(2);
            torrentInfo.Seeders.Should().Be(3);
            torrentInfo.Peers.Should().Be(3);
            torrentInfo.ImdbId.Should().Be(13884052);
            torrentInfo.TmdbId.Should().Be(117061);
            torrentInfo.TvdbId.Should().Be(397197);
            torrentInfo.TvMazeId.Should().Be(55377);
            torrentInfo.Year.Should().Be(2021);
            torrentInfo.IndexerFlags.Should().BeEquivalentTo(new[] { IndexerFlag.Scene });
            torrentInfo.Description.Should().Be(string.Join(Environment.NewLine, "Original Title: The Detective Is Already Dead", "Product-Link: https://torrent-syndikat.org/product.php?pid=62555", "Tags: sd, untouched, web, avc, sdr, sl, aac, c2", "Release Type: scene"));
        }

        [Test]
        public void should_report_capabilities()
        {
            Subject.SupportsPagination.Should().BeTrue();
            Subject.PageSize.Should().Be(30);
            Subject.Capabilities.LimitsDefault.Should().Be(30);
            Subject.Capabilities.LimitsMax.Should().Be(30);
            Subject.Capabilities.MovieSearchParams.Should().BeEquivalentTo(new[] { MovieSearchParam.Q });
            Subject.Capabilities.TvSearchParams.Should().BeEquivalentTo(new[] { TvSearchParam.Q, TvSearchParam.Season, TvSearchParam.Ep });
            Subject.Capabilities.MusicSearchParams.Should().BeEquivalentTo(new[] { MusicSearchParam.Q });
            Subject.Capabilities.BookSearchParams.Should().BeEquivalentTo(new[] { BookSearchParam.Q });
        }

        [Test]
        public void should_offer_main_and_alternative_domain()
        {
            Subject.IndexerUrls.Should().Equal("https://torrent-syndikat.org/", "https://tee-stube.org/");
        }

        [Test]
        public void should_only_create_custom_categories_for_tracker_categories()
        {
            var trackerCategories = new[]
            {
                "Apps / Windows", "Apps / Linux", "Apps / MacOS",
                "Spiele / Windows", "Spiele / MacOS", "Spiele / Linux", "Spiele / Playstation", "Spiele / Nintendo", "Spiele / XBOX",
                "Video / Filme", "Video / Serien", "Video / Sport", "Video / Musik",
                "Audio / Musik", "Audio / Hörbücher", "Audio / Podcasts",
                "eBook / Belletristik", "eBook / Sachbücher", "eBook / Comics", "eBook / Zeitungen", "eBook / Magazine",
                "Misc / Misc", "Misc / Grabbelkiste"
            };

            Subject.Capabilities.Categories.GetTorznabCategoryList().Where(c => c.Id >= 100000).Select(c => c.Name).Should().BeEquivalentTo(trackerCategories);
        }

        [Test]
        public async Task should_map_categories()
        {
            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            // Standard category picked from the release and the custom category of the tracker category
            var expected = new Dictionary<int, (int Standard, string Tracker)>
            {
                { 3851097, (2045, "Video / Filme") },       // movie 2160p
                { 3850809, (2040, "Video / Filme") },       // movie 1080p
                { 3850669, (2030, "Video / Filme") },       // movie sd
                { 3851111, (2010, "Video / Filme") },       // movie sd foreign
                { 3866391, (5045, "Video / Serien") },      // series 2160p
                { 3851177, (5040, "Video / Serien") },      // series 1080p
                { 3851064, (5030, "Video / Serien") },      // series sd
                { 3851030, (5020, "Video / Serien") },      // series 720p foreign
                { 3851155, (5060, "Video / Sport") },       // sports foreign
                { 3851142, (3020, "Video / Musik") },       // vmusic tagged 1080p and flac
                { 3851191, (3040, "Audio / Musik") },       // amusic flac
                { 3851193, (3010, "Audio / Musik") },       // amusic mp3
                { 3851090, (3030, "Audio / Hörbücher") },   // audiobook mp3
                { 3758974, (3050, "Audio / Podcasts") },    // podcast
                { 3835149, (7020, "eBook / Belletristik") }, // novel
                { 3846848, (7020, "eBook / Sachbücher") },  // nfiction
                { 3677177, (7030, "eBook / Comics") },      // comic
                { 3750111, (7010, "eBook / Zeitungen") },   // npaper
                { 3850793, (7010, "eBook / Magazine") },    // magazine
                { 3851163, (4050, "Spiele / Windows") },    // gwindows
                { 3851118, (4050, "Spiele / Linux") },      // glinux
                { 3851122, (4050, "Spiele / MacOS") },      // gmacos
                { 3816723, (1090, "Spiele / Playstation") }, // playstation
                { 3851046, (1090, "Spiele / Nintendo") },   // nintendo
                { 3327237, (1090, "Spiele / XBOX") },       // xbox
                { 3851181, (4010, "Apps / Windows") },      // awindows
                { 3848076, (4000, "Apps / Linux") },        // alinux
                { 3838484, (4030, "Apps / MacOS") },        // amacos foreign
                { 3795177, (8000, "Misc / Misc") },         // misc
                { 3328283, (8010, "Misc / Grabbelkiste") }  // grabbel
            };

            var customCategories = Subject.Capabilities.Categories.GetTorznabCategoryList().Where(c => c.Id >= 100000).ToDictionary(c => c.Name, c => c.Id);

            releases.ToDictionary(r => int.Parse(r.Guid.Split('=').Last()), r => r.Categories.Select(c => c.Id).ToArray())
                .Should().BeEquivalentTo(expected.ToDictionary(e => e.Key, e => new[] { e.Value.Standard, customCategories[e.Value.Tracker] }));
        }

        [Test]
        public async Task should_set_scene_flag_only_for_scene_releases()
        {
            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            releases.Where(r => r.IndexerFlags.Contains(IndexerFlag.Scene)).Select(r => r.Guid.Split('=').Last())
                .Should().BeEquivalentTo("3866391", "3851181", "3851155", "3851142", "3851111", "3851064", "3851030", "3850809", "3850793", "3850669", "3848076", "3795177", "3750111", "3677177", "3327237");
        }

        [Test]
        public async Task should_parse_release_without_product()
        {
            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            var torrentInfo = GetRelease(releases, 3851191) as TorrentInfo;

            torrentInfo.Title.Should().Be("The_Rolling_Stones-Out_Of_Control-PROMO-CDS-FLAC-1998-MAHOU");
            torrentInfo.ImdbId.Should().Be(0);
            torrentInfo.Year.Should().Be(0);
            torrentInfo.Genres.Should().BeEquivalentTo("Rock");
            torrentInfo.Description.Should().NotContain("Product-Link");
        }

        [Test]
        public async Task should_filter_several_release_types_in_parser()
        {
            ((TorrentSyndikatSettings)Subject.Definition.Settings).ReleaseTypes = new List<int> { (int)TorrentSyndikatReleaseTypes.Scene, (int)TorrentSyndikatReleaseTypes.O_Scene };

            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            // The API only takes a single release type
            _requests.Single().Url.Query.Should().NotContain("releaseType");
            releases.Should().HaveCount(22);
            releases.Select(r => r.Description).Should().OnlyContain(d => d.Contains("Release Type: scene") || d.Contains("Release Type: oscene"));
        }

        [Test]
        public async Task should_parse_release_without_tags_and_genres()
        {
            GivenRecentFeed();

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            var torrentInfo = GetRelease(releases, 3795177) as TorrentInfo;

            torrentInfo.Title.Should().Be("Sygic.GPS.Navigation.v26.5.4.ANDROiD-rGPDA");
            torrentInfo.Categories.Select(c => c.Id).Where(c => c < 100000).Should().Equal(8000);
            torrentInfo.Genres.Should().BeEmpty();
            torrentInfo.Description.Should().Be("Release Type: scene");
        }

        [Test]
        public async Task should_not_error_if_empty_response()
        {
            GivenResponse("{\"totalResults\":0,\"maxResults\":0,\"perPage\":0,\"nextPageId\":0,\"data\":[]}");

            var releases = (await Subject.Fetch(new BasicSearchCriteria())).Releases;

            releases.Should().BeEmpty();
        }

        [Test]
        public async Task should_not_error_if_data_is_null()
        {
            GivenResponse("{\"totalResults\":0,\"data\":null}");

            var result = await Subject.Fetch(new BasicSearchCriteria());

            result.Releases.Should().BeEmpty();
            result.Queries.Should().ContainSingle();
        }

        [TestCase(HttpStatusCode.Unauthorized)]
        [TestCase(HttpStatusCode.Forbidden)]
        public async Task should_warn_on_invalid_api_key(HttpStatusCode statusCode)
        {
            GivenResponse("{\"msg\":null}", statusCode);

            var result = await Subject.Fetch(new BasicSearchCriteria());

            result.Releases.Should().BeEmpty();

            // Auth failures are reported as invalid credentials instead of a generic indexer error with the response attached
            result.Queries.Should().BeEmpty();

            // There is no login, so the request is not retried
            _requests.Should().ContainSingle();

            ExceptionVerification.ExpectedWarns(2);
        }

        [Test]
        public async Task should_download_with_api_key_header()
        {
            // Smallest valid torrent file, the download is checked to be a torrent
            GivenResponse("d4:infod6:lengthi1e4:name1:a12:piece lengthi16384e6:pieces20:aaaaaaaaaaaaaaaaaaaaee", contentType: "application/x-bittorrent");

            var response = await Subject.Download(new Uri("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/download.php?id=3851097"));

            response.Data.Should().NotBeEmpty();
            _requests.Single().Url.FullUri.Should().Be("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/download.php?id=3851097");
            _requests.Single().Headers.GetSingleValue("apiKey").Should().Be("someapikey");
        }

        [Test]
        public void should_ask_for_api_v2_key_if_unauthorized()
        {
            var parser = new TorrentSyndikatParser((TorrentSyndikatSettings)Subject.Definition.Settings, Subject.Capabilities.Categories);
            var request = new IndexerRequest("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/all.php", HttpAccept.Json);
            var response = new HttpResponse(request.HttpRequest, new HttpHeader { { "Content-Type", "application/json" } }, new CookieCollection(), "{\"msg\":\"Ungültiger API-Key\"}", 0, HttpStatusCode.Unauthorized);

            Assert.Throws<IndexerAuthException>(() => parser.ParseResponse(new IndexerResponse(request, response)))
                .Message.Should().Be("API request failed: Ungültiger API-Key. API v2 needs its own API key, the API v1 key does not work");
        }

        [Test]
        public async Task should_warn_on_bad_request()
        {
            GivenResponse("{\"msg\":\"Ungültige Torrent-ID\"}", HttpStatusCode.BadRequest);

            var result = await Subject.Fetch(new BasicSearchCriteria());

            result.Releases.Should().BeEmpty();
            result.Queries.Should().ContainSingle().Which.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

            ExceptionVerification.ExpectedWarns(2);
        }

        [Test]
        public async Task should_warn_on_non_json_response()
        {
            GivenResponse("<?xml version='1.0' encoding='UTF-8'?><rss version='2.0'><channel><title>TS-RSS</title></channel></rss>", contentType: "application/xml");

            var result = await Subject.Fetch(new BasicSearchCriteria());

            result.Releases.Should().BeEmpty();
            result.Queries.Should().ContainSingle();

            ExceptionVerification.ExpectedWarns(1);
        }
    }
}
