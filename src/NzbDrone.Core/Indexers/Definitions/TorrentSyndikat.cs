using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FluentValidation;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.Annotations;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Indexers.Exceptions;
using NzbDrone.Core.Indexers.Settings;
using NzbDrone.Core.IndexerSearch.Definitions;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Validation;

namespace NzbDrone.Core.Indexers.Definitions
{
    public class TorrentSyndikat : TorrentIndexerBase<TorrentSyndikatSettings>
    {
        public const string ApiPath = "api_9djWe8Tb2NE3p6opyqnh/v2/torrents/";
        public const string ApiKeyHeader = "apiKey";

        public override string Name => "TorrentSyndikat";
        public override string[] IndexerUrls => new[]
        {
            "https://torrent-syndikat.org/",
            "https://tee-stube.org/"
        };
        public override string Description => "A German general tracker";
        public override string Language => "de-DE";
        public override Encoding Encoding => Encoding.UTF8;
        public override IndexerPrivacy Privacy => IndexerPrivacy.Private;
        public override IndexerCapabilities Capabilities => SetCapabilities();
        public override bool SupportsPagination => true;
        public override int PageSize => TorrentSyndikatRequestGenerator.PageSize;

        public TorrentSyndikat(IIndexerHttpClient httpClient, IEventAggregator eventAggregator, IIndexerStatusService indexerStatusService, IConfigService configService, Logger logger)
            : base(httpClient, eventAggregator, indexerStatusService, configService, logger)
        {
        }

        public override IIndexerRequestGenerator GetRequestGenerator()
        {
            return new TorrentSyndikatRequestGenerator() { Settings = Settings, Capabilities = Capabilities };
        }

        public override IParseIndexerResponse GetParser()
        {
            return new TorrentSyndikatParser(Settings, Capabilities.Categories);
        }

        protected override Task<HttpRequest> GetDownloadRequest(Uri link)
        {
            var request = new HttpRequestBuilder(link.AbsoluteUri)
                .SetHeader(ApiKeyHeader, Settings.ApiKey)
                .Build();

            return Task.FromResult(request);
        }

        // The API key is sent with every request, there is no login to retry
        protected override bool CheckIfLoginNeeded(HttpResponse httpResponse)
        {
            return false;
        }

        private IndexerCapabilities SetCapabilities()
        {
            var caps = new IndexerCapabilities
            {
                LimitsDefault = PageSize,
                LimitsMax = PageSize,
                TvSearchParams = new List<TvSearchParam>
                                   {
                                       TvSearchParam.Q, TvSearchParam.Season, TvSearchParam.Ep
                                   },
                MovieSearchParams = new List<MovieSearchParam>
                                   {
                                       MovieSearchParam.Q
                                   },
                MusicSearchParams = new List<MusicSearchParam>
                                   {
                                       MusicSearchParam.Q
                                   },
                BookSearchParams = new List<BookSearchParam>
                                   {
                                       BookSearchParam.Q
                                   },
                Flags = new List<IndexerFlag>
                {
                    IndexerFlag.Scene
                }
            };

            // Tracker categories are the API's subcategories
            // The quality and language categories without description are picked by the parser from the tags and the foreign flag
            caps.Categories.AddCategoryMapping("awindows", NewznabStandardCategory.PC0day, "Apps / Windows");
            caps.Categories.AddCategoryMapping("alinux", NewznabStandardCategory.PC, "Apps / Linux");
            caps.Categories.AddCategoryMapping("amacos", NewznabStandardCategory.PCMac, "Apps / MacOS");

            caps.Categories.AddCategoryMapping("gwindows", NewznabStandardCategory.PCGames, "Spiele / Windows");
            caps.Categories.AddCategoryMapping("gmacos", NewznabStandardCategory.PCGames, "Spiele / MacOS");
            caps.Categories.AddCategoryMapping("glinux", NewznabStandardCategory.PCGames, "Spiele / Linux");
            caps.Categories.AddCategoryMapping("playstation", NewznabStandardCategory.ConsoleOther, "Spiele / Playstation");
            caps.Categories.AddCategoryMapping("nintendo", NewznabStandardCategory.ConsoleOther, "Spiele / Nintendo");
            caps.Categories.AddCategoryMapping("xbox", NewznabStandardCategory.ConsoleOther, "Spiele / XBOX");

            caps.Categories.AddCategoryMapping("movie", NewznabStandardCategory.Movies, "Video / Filme");
            caps.Categories.AddCategoryMapping("movie", NewznabStandardCategory.MoviesUHD);
            caps.Categories.AddCategoryMapping("movie", NewznabStandardCategory.MoviesHD);
            caps.Categories.AddCategoryMapping("movie", NewznabStandardCategory.MoviesSD);
            caps.Categories.AddCategoryMapping("movie", NewznabStandardCategory.MoviesForeign);
            caps.Categories.AddCategoryMapping("series", NewznabStandardCategory.TV, "Video / Serien");
            caps.Categories.AddCategoryMapping("series", NewznabStandardCategory.TVUHD);
            caps.Categories.AddCategoryMapping("series", NewznabStandardCategory.TVHD);
            caps.Categories.AddCategoryMapping("series", NewznabStandardCategory.TVSD);
            caps.Categories.AddCategoryMapping("series", NewznabStandardCategory.TVForeign);
            caps.Categories.AddCategoryMapping("sports", NewznabStandardCategory.TVSport, "Video / Sport");
            caps.Categories.AddCategoryMapping("vmusic", NewznabStandardCategory.AudioVideo, "Video / Musik");

            caps.Categories.AddCategoryMapping("amusic", NewznabStandardCategory.Audio, "Audio / Musik");
            caps.Categories.AddCategoryMapping("amusic", NewznabStandardCategory.AudioLossless);
            caps.Categories.AddCategoryMapping("amusic", NewznabStandardCategory.AudioMP3);
            caps.Categories.AddCategoryMapping("audiobook", NewznabStandardCategory.AudioAudiobook, "Audio / Hörbücher");
            caps.Categories.AddCategoryMapping("podcast", NewznabStandardCategory.AudioOther, "Audio / Podcasts");

            caps.Categories.AddCategoryMapping("novel", NewznabStandardCategory.BooksEBook, "eBook / Belletristik");
            caps.Categories.AddCategoryMapping("nfiction", NewznabStandardCategory.BooksEBook, "eBook / Sachbücher");
            caps.Categories.AddCategoryMapping("comic", NewznabStandardCategory.BooksComics, "eBook / Comics");
            caps.Categories.AddCategoryMapping("npaper", NewznabStandardCategory.BooksMags, "eBook / Zeitungen");
            caps.Categories.AddCategoryMapping("magazine", NewznabStandardCategory.BooksMags, "eBook / Magazine");

            caps.Categories.AddCategoryMapping("misc", NewznabStandardCategory.Other, "Misc / Misc");
            caps.Categories.AddCategoryMapping("grabbel", NewznabStandardCategory.OtherMisc, "Misc / Grabbelkiste");

            return caps;
        }
    }

    public class TorrentSyndikatRequestGenerator : IIndexerRequestGenerator
    {
        // The API always returns 30 results per page
        public const int PageSize = 30;

        public TorrentSyndikatSettings Settings { get; set; }
        public IndexerCapabilities Capabilities { get; set; }

        private static readonly Regex SeasonRegex = new(@"(^|\s)(s\d{2})(\s|$)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly Dictionary<string, string> ParentCategories = new()
        {
            { "awindows", "apps" },
            { "alinux", "apps" },
            { "amacos", "apps" },
            { "gwindows", "games" },
            { "glinux", "games" },
            { "gmacos", "games" },
            { "playstation", "games" },
            { "nintendo", "games" },
            { "xbox", "games" },
            { "movie", "video" },
            { "series", "video" },
            { "sports", "video" },
            { "vmusic", "video" },
            { "amusic", "audio" },
            { "audiobook", "audio" },
            { "podcast", "audio" },
            { "novel", "ebook" },
            { "nfiction", "ebook" },
            { "comic", "ebook" },
            { "npaper", "ebook" },
            { "magazine", "ebook" },
            { "misc", "misc" },
            { "grabbel", "misc" }
        };

        // Searches by IMDb/TMDb id are not supported: uniqueId.php pages by cursor, so only the newest 30 releases of a movie could be returned
        private IndexerPageableRequestChain GetRequestChain(SearchCriteriaBase searchCriteria, string term)
        {
            var pageableRequests = new IndexerPageableRequestChain();

            var pages = GetPages(searchCriteria, term);

            if (!pages.Any())
            {
                return pageableRequests;
            }

            // Exactly one request per page: releaseType, cat and subCat only accept a single value,
            // so they are only filtered by the API if one value covers the search, otherwise the parser and Prowlarr filter the results
            var parameters = new NameValueCollection();
            var releaseTypes = TorrentSyndikatParser.GetReleaseTypeFilter(Settings.ReleaseTypes);

            if (releaseTypes.Count == 1)
            {
                parameters.Add("releaseType", releaseTypes.Single());
            }

            if (!string.IsNullOrWhiteSpace(term))
            {
                // Suffix a season like `s01` surrounded by whitespace with *
                // That way we also search for single episodes in a whole season search
                parameters.Add("searchTerm", SeasonRegex.Replace(term.Trim(), @"$1$2*$3"));
            }

            var categoryFilter = GetCategoryFilter(searchCriteria.Categories);

            if (categoryFilter.HasValue)
            {
                parameters.Add(categoryFilter.Value.Key, categoryFilter.Value.Value);
            }

            // Prowlarr stops at the first page that isn't full
            pageableRequests.Add(pages.Select(page => GetRequest("all.php", WithPage(parameters, page))).ToList());

            return pageableRequests;
        }

        // The pages needed for the requested offset and limit, the API always returns 30 results per page
        private static List<int> GetPages(SearchCriteriaBase searchCriteria, string term)
        {
            var offset = searchCriteria.Offset ?? 0;

            // Only searches with a search term page by number, without one the id of the last torrent is used as cursor
            if (string.IsNullOrWhiteSpace(term))
            {
                return offset > 0 ? new List<int>() : new List<int> { 1 };
            }

            var limit = searchCriteria.Limit is > 0 ? searchCriteria.Limit.Value : PageSize;
            var firstPage = (offset / PageSize) + 1;
            var lastPage = (offset + limit + PageSize - 1) / PageSize;

            return Enumerable.Range(firstPage, lastPage - firstPage + 1).ToList();
        }

        private static NameValueCollection WithPage(NameValueCollection parameters, int page)
        {
            var result = new NameValueCollection(parameters);

            if (page > 1)
            {
                result.Add("pageId", page.ToString());
            }

            return result;
        }

        // A single subcategory is filtered by subCat and several subcategories of one category by cat
        // Searches without category or spanning several categories are not filtered, Prowlarr removes the results of categories that were not requested
        private KeyValuePair<string, string>? GetCategoryFilter(int[] categories)
        {
            var subCats = Capabilities.Categories.MapTorznabCapsToTrackers(categories);
            var cats = subCats.Select(subCat => ParentCategories[subCat]).Distinct().ToList();

            if (cats.Count != 1)
            {
                return null;
            }

            return subCats.Count == 1
                ? new KeyValuePair<string, string>("subCat", subCats.Single())
                : new KeyValuePair<string, string>("cat", cats.Single());
        }

        private IndexerRequest GetRequest(string endpoint, NameValueCollection parameters)
        {
            var query = parameters.GetQueryString();
            var searchUrl = $"{Settings.BaseUrl.TrimEnd('/')}/{TorrentSyndikat.ApiPath}{endpoint}{(query.IsNullOrWhiteSpace() ? "" : "?" + query)}";

            var request = new IndexerRequest(searchUrl, HttpAccept.Json);
            request.HttpRequest.Headers.Set(TorrentSyndikat.ApiKeyHeader, Settings.ApiKey);

            return request;
        }

        public IndexerPageableRequestChain GetSearchRequests(MovieSearchCriteria searchCriteria)
        {
            return GetRequestChain(searchCriteria, searchCriteria.SanitizedSearchTerm);
        }

        public IndexerPageableRequestChain GetSearchRequests(MusicSearchCriteria searchCriteria)
        {
            return GetRequestChain(searchCriteria, searchCriteria.SanitizedSearchTerm);
        }

        public IndexerPageableRequestChain GetSearchRequests(TvSearchCriteria searchCriteria)
        {
            return GetRequestChain(searchCriteria, searchCriteria.SanitizedTvSearchString);
        }

        public IndexerPageableRequestChain GetSearchRequests(BookSearchCriteria searchCriteria)
        {
            return GetRequestChain(searchCriteria, searchCriteria.SanitizedSearchTerm);
        }

        public IndexerPageableRequestChain GetSearchRequests(BasicSearchCriteria searchCriteria)
        {
            return GetRequestChain(searchCriteria, searchCriteria.SanitizedSearchTerm);
        }

        public Func<IDictionary<string, string>> GetCookies { get; set; }
        public Action<IDictionary<string, string>, DateTime?> CookiesUpdater { get; set; }
    }

    public class TorrentSyndikatParser : IParseIndexerResponse
    {
        private static readonly HashSet<string> UhdResolutions = new() { "2160p", "4320p" };
        private static readonly HashSet<string> HdResolutions = new() { "1080p", "1080i", "720p" };
        private static readonly HashSet<string> LosslessCodecs = new() { "flac", "alac", "pcm" };

        private readonly TorrentSyndikatSettings _settings;
        private readonly IndexerCapabilitiesCategories _categories;

        public TorrentSyndikatParser(TorrentSyndikatSettings settings, IndexerCapabilitiesCategories categories)
        {
            _settings = settings;
            _categories = categories;
        }

        // The API names of the selected release types, empty if all or none are selected as both mean no filter
        public static List<string> GetReleaseTypeFilter(IEnumerable<int> releaseTypes)
        {
            var names = releaseTypes.Select(t => ((TorrentSyndikatReleaseTypes)t).ToString().Replace("_", "").ToLowerInvariant()).Distinct().ToList();

            return names.Count == Enum.GetValues<TorrentSyndikatReleaseTypes>().Length ? new List<string>() : names;
        }

        public IList<ReleaseInfo> ParseResponse(IndexerResponse indexerResponse)
        {
            var httpResponse = indexerResponse.HttpResponse;

            if (httpResponse.StatusCode != HttpStatusCode.OK)
            {
                STJson.TryDeserialize<TorrentSyndikatErrorResponse>(httpResponse.ResponseData, out var error);
                var message = error?.Msg ?? httpResponse.StatusCode.ToString();

                if (httpResponse.StatusCode == HttpStatusCode.Unauthorized)
                {
                    throw new IndexerAuthException($"API request failed: {message}. API v2 needs its own API key, the API v1 key does not work");
                }

                if (httpResponse.StatusCode == HttpStatusCode.Forbidden)
                {
                    throw new IndexerAuthException($"API request failed: {message}");
                }

                throw new IndexerException(indexerResponse, $"Unexpected response status {httpResponse.StatusCode} code from indexer request: {message}");
            }

            if (!httpResponse.Headers.ContentType.Contains(HttpAccept.Json.Value))
            {
                throw new IndexerException(indexerResponse, $"Unexpected response header {httpResponse.Headers.ContentType} from indexer request, expected {HttpAccept.Json.Value}");
            }

            var releaseInfos = new List<ReleaseInfo>();
            var releaseTypes = GetReleaseTypeFilter(_settings.ReleaseTypes);
            var jsonResponse = STJson.Deserialize<TorrentSyndikatResponse>(httpResponse.ResponseData);

            foreach (var row in jsonResponse?.Data ?? Array.Empty<TorrentSyndikatTorrent>())
            {
                if (releaseTypes.Any() && !releaseTypes.Contains(row.ReleaseType))
                {
                    continue;
                }

                var details = $"{_settings.BaseUrl}details.php?id={row.Id}";

                var release = new TorrentInfo
                {
                    MinimumRatio = 1,
                    MinimumSeedTime = 96 * 60 * 60,
                    DownloadVolumeFactor = 1,
                    UploadVolumeFactor = 1,
                    Guid = details,
                    InfoUrl = details,
                    DownloadUrl = $"{_settings.BaseUrl.TrimEnd('/')}/{TorrentSyndikat.ApiPath}download.php?id={row.Id}",
                    Title = row.Name,
                    Categories = ParseCategories(row),
                    PublishDate = DateTimeUtil.UnixTimestampToDateTime(row.Added),
                    Size = row.Size,
                    Files = row.Files,
                    Seeders = row.Seeders,
                    Peers = row.Seeders,
                    Grabs = row.Downloads,
                    Genres = row.Genres?.Select(g => g.Name).ToList() ?? new List<string>(),
                    IndexerFlags = row.ReleaseType == "scene" ? new HashSet<IndexerFlag> { IndexerFlag.Scene } : new HashSet<IndexerFlag>()
                };

                var descriptions = new List<string>();

                if (row.Product != null)
                {
                    release.ImdbId = row.Product.ImdbId.GetValueOrDefault();
                    release.TmdbId = row.Product.TmdbId.GetValueOrDefault();
                    release.TvdbId = row.Product.TvdbId.GetValueOrDefault();
                    release.TvMazeId = row.Product.TvmazeId.GetValueOrDefault();
                    release.Year = row.Product.Year.GetValueOrDefault();

                    if (row.Product.Title.IsNotNullOrWhiteSpace())
                    {
                        descriptions.Add("Title: " + row.Product.Title);
                    }

                    if (row.Product.TitleOrigin.IsNotNullOrWhiteSpace())
                    {
                        descriptions.Add("Original Title: " + row.Product.TitleOrigin);
                    }

                    descriptions.Add($"Product-Link: {_settings.BaseUrl}product.php?pid={row.Product.Pid}");
                }

                if (row.Tags is { Count: > 0 })
                {
                    descriptions.Add("Tags: " + string.Join(", ", row.Tags));
                }

                if (row.ReleaseType.IsNotNullOrWhiteSpace())
                {
                    descriptions.Add("Release Type: " + row.ReleaseType);
                }

                if (descriptions.Any())
                {
                    release.Description = string.Join(Environment.NewLine, descriptions);
                }

                releaseInfos.Add(release);
            }

            return releaseInfos.ToArray();
        }

        private List<IndexerCategory> ParseCategories(TorrentSyndikatTorrent row)
        {
            var mappedCategories = _categories.MapTrackerCatToNewznab(row.SubCat);

            // The first standard category of a subcategory is its main category, the others are picked from the release
            var standardCategory = GetQualityCategory(row) ?? mappedCategories.FirstOrDefault(c => c.Id < 100000);

            return mappedCategories
                .Where(c => c.Id >= 100000)
                .Prepend(standardCategory)
                .Where(c => c != null)
                .ToList();
        }

        private static IndexerCategory GetQualityCategory(TorrentSyndikatTorrent row)
        {
            var tags = row.Tags ?? new List<string>();

            return row.SubCat switch
            {
                "movie" => GetVideoCategory(row, tags, NewznabStandardCategory.MoviesForeign, NewznabStandardCategory.MoviesUHD, NewznabStandardCategory.MoviesHD, NewznabStandardCategory.MoviesSD),
                "series" => GetVideoCategory(row, tags, NewznabStandardCategory.TVForeign, NewznabStandardCategory.TVUHD, NewznabStandardCategory.TVHD, NewznabStandardCategory.TVSD),
                "amusic" when tags.Any(LosslessCodecs.Contains) => NewznabStandardCategory.AudioLossless,
                "amusic" when tags.Contains("mp3") => NewznabStandardCategory.AudioMP3,
                _ => null
            };
        }

        // Foreign releases are only in the foreign category, so unselecting it excludes them
        private static IndexerCategory GetVideoCategory(TorrentSyndikatTorrent row, List<string> tags, IndexerCategory foreign, IndexerCategory uhd, IndexerCategory hd, IndexerCategory sd)
        {
            if (row.IsForeign == true)
            {
                return foreign;
            }

            if (tags.Any(UhdResolutions.Contains))
            {
                return uhd;
            }

            if (tags.Any(HdResolutions.Contains))
            {
                return hd;
            }

            return tags.Contains("sd") ? sd : null;
        }

        public Action<IDictionary<string, string>, DateTime?> CookiesUpdater { get; set; }
    }

    public class TorrentSyndikatSettingsValidator : NoAuthSettingsValidator<TorrentSyndikatSettings>
    {
        public TorrentSyndikatSettingsValidator()
        {
            RuleFor(c => c.ApiKey).NotEmpty();
        }
    }

    public class TorrentSyndikatSettings : NoAuthTorrentBaseSettings
    {
        private static readonly TorrentSyndikatSettingsValidator Validator = new();

        public TorrentSyndikatSettings()
        {
            ApiKey = "";
            ReleaseTypes = new List<int>();
        }

        [FieldDefinition(2, Label = "ApiKey", Privacy = PrivacyLevel.ApiKey, HelpText = "IndexerTorrentSyndikatSettingsApiKeyHelpText")]
        public string ApiKey { get; set; }

        [FieldDefinition(3, Label = "Release Types", Type = FieldType.Select, SelectOptions = typeof(TorrentSyndikatReleaseTypes))]
        public IEnumerable<int> ReleaseTypes { get; set; }

        public override NzbDroneValidationResult Validate()
        {
            return new NzbDroneValidationResult(Validator.Validate(this));
        }
    }

    public enum TorrentSyndikatReleaseTypes
    {
        [FieldOption]
        P2P = 1,
        [FieldOption]
        Scene = 2,
        [FieldOption]
        O_Scene = 3
    }

    internal class TorrentSyndikatResponse
    {
        public IReadOnlyCollection<TorrentSyndikatTorrent> Data { get; init; }
    }

    internal class TorrentSyndikatErrorResponse
    {
        public string Msg { get; init; }
    }

    internal class TorrentSyndikatTorrent
    {
        public int Id { get; init; }
        public string Name { get; init; }
        public long Added { get; init; }
        public bool? IsForeign { get; init; }
        public long Size { get; init; }
        public string SubCat { get; init; }
        public int? Files { get; init; }
        public int? Downloads { get; init; }
        public int? Seeders { get; init; }
        public string ReleaseType { get; init; }
        public IReadOnlyCollection<TorrentSyndikatGenre> Genres { get; init; }
        public List<string> Tags { get; init; }
        public TorrentSyndikatProduct Product { get; init; }
    }

    internal class TorrentSyndikatGenre
    {
        public string Name { get; init; }
    }

    internal class TorrentSyndikatProduct
    {
        public int Pid { get; init; }
        public string Title { get; init; }
        public string TitleOrigin { get; init; }
        public int? Year { get; init; }
        public int? ImdbId { get; init; }
        public int? TmdbId { get; init; }
        public int? TvdbId { get; init; }
        public int? TvmazeId { get; init; }
    }
}
