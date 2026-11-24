using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Indexers;
using NzbDrone.Core.Indexers.Definitions;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.IndexerTests.TorrentSyndikatTests
{
    public class TorrentSyndikatRequestGeneratorFixture : CoreTest<TorrentSyndikatRequestGenerator>
    {
        [SetUp]
        public void Setup()
        {
            Subject.Settings = new TorrentSyndikatSettings
            {
                BaseUrl = "https://torrent-syndikat.org/",
                ApiKey = "abcd"
            };

            Subject.Capabilities = Mocker.Resolve<TorrentSyndikat>().Capabilities;
        }

        private static List<IndexerRequest> GetRequests(IndexerPageableRequestChain chain)
        {
            return chain.GetAllTiers().SelectMany(r => r).ToList();
        }

        private int GetCustomCategory(string name)
        {
            return Subject.Capabilities.Categories.GetTorznabCategoryList().Single(c => c.Name == name).Id;
        }

        private static string GetParameter(IndexerRequest request, string name)
        {
            return Regex.Match(request.Url.Query, $@"(?:^|&){name}=([^&]*)").Groups[1].Value;
        }

        [Test]
        public void should_search_all_endpoint_with_api_key_header()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria { SearchTerm = "Spider-Man" }));

            requests.Should().ContainSingle();
            requests[0].Url.FullUri.Should().Be("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/all.php?searchTerm=Spider-Man");
            requests[0].HttpRequest.Headers.GetSingleValue("apiKey").Should().Be("abcd");
        }

        [Test]
        public void should_not_send_parameters_for_rss()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria()));

            requests.Single().Url.FullUri.Should().Be("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/all.php");
            requests.Single().HttpRequest.Headers.GetSingleValue("apiKey").Should().Be("abcd");
        }

        [Test]
        public void should_request_json()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria { SearchTerm = "Spider-Man", Categories = [5000] }))
                .Concat(GetRequests(Subject.GetSearchRequests(new MovieSearchCriteria { SearchTerm = "Spider-Man 2026", Categories = [2000] })))
                .ToList();

            requests.Should().HaveCount(2);
            requests.Should().OnlyContain(r => r.HttpRequest.Headers.Accept == "application/json");
        }

        [Test]
        public void should_use_alternative_domain()
        {
            Subject.Settings.BaseUrl = "https://tee-stube.org/";

            var requests = GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria { SearchTerm = "Spider-Man" }));

            requests.Single().Url.FullUri.Should().StartWith("https://tee-stube.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/all.php?");
        }

        [Test]
        public void should_send_one_request_with_category_filter_if_possible()
        {
            // Default sync categories of the *arr applications and some single categories
            // A single subcategory is filtered by subCat, several of one category by cat, several categories are not filtered
            var cases = new Dictionary<string, (int[] Categories, string[] Filters)>
            {
                { "Radarr", (new[] { 2000, 2010, 2020, 2030, 2040, 2045, 2050, 2060, 2070, 2080, 2090 }, new[] { "subCat=movie" }) },
                { "Sonarr", (new[] { 5000, 5010, 5020, 5030, 5040, 5045, 5050, 5090 }, new[] { "cat=video" }) },
                { "Lidarr", (new[] { 3000, 3010, 3030, 3040, 3050, 3060 }, new[] { "" }) },
                { "Readarr", (new[] { 3030, 7000, 7010, 7020, 7030, 7040, 7050, 7060 }, new[] { "" }) },
                { "Mylar", (new[] { 7030 }, new[] { "subCat=comic" }) },
                { "Movies/UHD", (new[] { 2045 }, new[] { "subCat=movie" }) },
                { "TV/UHD", (new[] { 5045 }, new[] { "subCat=series" }) },
                { "Ebooks", (new[] { 7000 }, new[] { "cat=ebook" }) },
                { "PC", (new[] { 4000 }, new[] { "" }) },
                { "Video / Serien", (new[] { GetCustomCategory("Video / Serien") }, new[] { "subCat=series" }) },
                { "All", (new[] { 1000, 2000, 3000, 4000, 5000, 7000, 8000 }, new[] { "" }) },
                { "None", (Array.Empty<int>(), new[] { "" }) }
            };

            var actual = cases.ToDictionary(c => c.Key, c => GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria { SearchTerm = "test", Categories = c.Value.Categories }))
                .Select(r => Regex.Match(r.Url.Query, "(?:subCat|cat)=[^&]+").Value).ToArray());

            actual.Should().BeEquivalentTo(cases.ToDictionary(c => c.Key, c => c.Value.Filters));
        }

        [Test]
        public void should_filter_each_tracker_category_by_its_subcategory()
        {
            var trackerCategories = Subject.Capabilities.Categories.GetTorznabCategoryList().Where(c => c.Id >= 100000).ToList();

            var subCats = trackerCategories.Select(c => GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria { SearchTerm = "test", Categories = [c.Id] })).Single())
                .Select(r => GetParameter(r, "subCat"))
                .ToList();

            subCats.Should().HaveCount(23).And.OnlyHaveUniqueItems().And.BeEquivalentTo(Subject.Capabilities.Categories.GetTrackerCategories());
        }

        [Test]
        public void should_filter_single_release_type()
        {
            Subject.Settings.ReleaseTypes = new List<int> { (int)TorrentSyndikatReleaseTypes.O_Scene };

            var requests = GetRequests(Subject.GetSearchRequests(new MovieSearchCriteria { SearchTerm = "test", Categories = [2000] }));

            requests.Select(r => GetParameter(r, "releaseType")).Should().BeEquivalentTo("oscene");
        }

        [Test]
        public void should_not_filter_several_release_types_by_api()
        {
            // The parser removes the release type that wasn't selected
            Subject.Settings.ReleaseTypes = new List<int> { (int)TorrentSyndikatReleaseTypes.P2P, (int)TorrentSyndikatReleaseTypes.Scene };

            var requests = GetRequests(Subject.GetSearchRequests(new TvSearchCriteria { SearchTerm = "test", Categories = [5000] }));

            requests.Single().Url.Query.Should().Be("searchTerm=test&cat=video");
        }

        [Test]
        public void should_not_filter_release_type_if_all_are_selected()
        {
            Subject.Settings.ReleaseTypes = new List<int> { (int)TorrentSyndikatReleaseTypes.P2P, (int)TorrentSyndikatReleaseTypes.Scene, (int)TorrentSyndikatReleaseTypes.O_Scene };

            var requests = GetRequests(Subject.GetSearchRequests(new BasicSearchCriteria { SearchTerm = "test" }));

            requests.Single().Url.Query.Should().NotContain("releaseType");
        }

        [Test]
        public void should_add_wildcard_to_season_search()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new TvSearchCriteria { SearchTerm = "Dig 2026", Season = 1, Categories = [5000] }));

            requests.Should().OnlyContain(r => GetParameter(r, "searchTerm") == "Dig+2026+S01*");
        }

        [Test]
        public void should_not_add_wildcard_to_episode_search()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new TvSearchCriteria { SearchTerm = "Dig 2026", Season = 1, Episode = "6", Categories = [5000] }));

            requests.Should().OnlyContain(r => GetParameter(r, "searchTerm") == "Dig+2026+S01E06");
        }

        [Test]
        public void should_search_daily_episode_by_date()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new TvSearchCriteria { SearchTerm = "The Daily Show", Season = 2026, Episode = "11/24", Categories = [5000] }));

            requests.Single().Url.Query.Should().Contain("searchTerm=The+Daily+Show+2026.11.24");
        }

        [TestCase("Spider-Man", 2000)]
        [TestCase("Rolling Stones", 3000)]
        [TestCase("Carnival of Twisted Shadows", 7000)]
        public void should_use_search_term_for_search_types(string term, int category)
        {
            var criteria = new List<SearchCriteriaBase>
            {
                new MovieSearchCriteria { SearchTerm = term, Categories = [category] },
                new MusicSearchCriteria { SearchTerm = term, Categories = [category] },
                new BookSearchCriteria { SearchTerm = term, Categories = [category] },
                new BasicSearchCriteria { SearchTerm = term, Categories = [category] }
            };

            var requests = criteria.SelectMany(c => GetRequests(c switch
            {
                MovieSearchCriteria movie => Subject.GetSearchRequests(movie),
                MusicSearchCriteria music => Subject.GetSearchRequests(music),
                BookSearchCriteria book => Subject.GetSearchRequests(book),
                _ => Subject.GetSearchRequests((BasicSearchCriteria)c)
            })).ToList();

            requests.Should().OnlyContain(r => r.Url.Path.EndsWith("/all.php") && GetParameter(r, "searchTerm") == term.Replace(' ', '+'));
        }

        [Test]
        public void should_search_movies_by_text_even_with_ids()
        {
            var requests = GetRequests(Subject.GetSearchRequests(new MovieSearchCriteria { SearchTerm = "Spider-Man", ImdbId = "22084616", TmdbId = 969681, Categories = [2000] }));

            requests.Single().Url.FullUri.Should().Be("https://torrent-syndikat.org/api_9djWe8Tb2NE3p6opyqnh/v2/torrents/all.php?searchTerm=Spider-Man&subCat=movie");
        }

        // Searches with a term page by number, without one the API pages by cursor which can't be requested
        // The pages of one search are a single pageable request, so Prowlarr stops at the first page that isn't full
        [TestCase("test", 0, 30, new[] { "" })]
        [TestCase("test", 30, 30, new[] { "2" })]
        [TestCase("test", 60, 30, new[] { "3" })]
        [TestCase("test", 0, 100, new[] { "", "2", "3", "4" })]
        [TestCase("test", 100, 100, new[] { "4", "5", "6", "7" })]
        [TestCase("test", 30, 100, new[] { "2", "3", "4", "5" })]
        [TestCase(null, 0, 100, new[] { "" })]
        [TestCase(null, 30, 30, new string[0])]
        public void should_request_pages_by_offset_and_limit(string term, int offset, int limit, string[] pageIds)
        {
            var chain = Subject.GetSearchRequests(new TvSearchCriteria { SearchTerm = term, Categories = [5000], Limit = limit, Offset = offset });

            chain.GetAllTiers().Should().HaveCount(pageIds.Length == 0 ? 0 : 1);
            GetRequests(chain).Select(r => GetParameter(r, "pageId")).Should().Equal(pageIds);
        }
    }
}
