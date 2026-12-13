using System;
using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.LanguageSlots
{
    public class LanguageSlotStatus
    {
        public int EpisodeId { get; set; }
        public List<Language> Filled { get; set; } = new();
        public List<Language> Missing { get; set; } = new();
    }

    public class LanguageSlotCutoff
    {
        public List<int> SeriesIds { get; set; } = new();
        public List<int> EpisodeIds { get; set; } = new();
    }

    // Episode counts for one wanted language in one season, the slot version of the season's EpisodeFileCount/EpisodeCount
    public class LanguageSlotStatistics
    {
        public int SeasonNumber { get; set; }
        public Language Language { get; set; }
        public int EpisodeFileCount { get; set; }
        public int EpisodeCount { get; set; }
    }

    public interface ILanguageSlotStatusService
    {
        Dictionary<int, LanguageSlotStatus> GetStatus(Series series, List<Episode> episodes);
        List<LanguageSlotStatistics> GetStatistics(Series series);
        Dictionary<int, List<LanguageSlotStatistics>> GetStatistics();
        List<int> GetEpisodeIdsWithMissingSlots();
        LanguageSlotCutoff GetCutoffUnmet(List<QualitiesBelowCutoff> qualitiesBelowCutoff);
    }

    // Slot state per episode for series with several wanted languages, used by Wanted/Missing, Cutoff Unmet and searches.
    // Only depends on repositories so the episode services can use it.
    public class LanguageSlotStatusService : ILanguageSlotStatusService
    {
        private readonly ISeriesRepository _seriesRepository;
        private readonly IEpisodeRepository _episodeRepository;
        private readonly IMediaFileRepository _mediaFileRepository;
        private readonly IAdditionalEpisodeFileRepository _additionalEpisodeFileRepository;

        public LanguageSlotStatusService(ISeriesRepository seriesRepository,
                                         IEpisodeRepository episodeRepository,
                                         IMediaFileRepository mediaFileRepository,
                                         IAdditionalEpisodeFileRepository additionalEpisodeFileRepository)
        {
            _seriesRepository = seriesRepository;
            _episodeRepository = episodeRepository;
            _mediaFileRepository = mediaFileRepository;
            _additionalEpisodeFileRepository = additionalEpisodeFileRepository;
        }

        public Dictionary<int, LanguageSlotStatus> GetStatus(Series series, List<Episode> episodes)
        {
            var result = new Dictionary<int, LanguageSlotStatus>();

            if (!series.IsMultiLanguage())
            {
                return result;
            }

            var filesByEpisode = GetFilesByEpisode(series, episodes);
            var wanted = LanguageSlotHelper.GetWantedLanguages(series);

            foreach (var episode in episodes)
            {
                var filled = filesByEpisode[episode.Id]
                    .SelectMany(f => LanguageSlotHelper.GetSlots(series, f))
                    .ToHashSet();

                result[episode.Id] = new LanguageSlotStatus
                {
                    EpisodeId = episode.Id,
                    Filled = wanted.Where(filled.Contains).ToList(),
                    Missing = wanted.Where(l => !filled.Contains(l)).ToList()
                };
            }

            return result;
        }

        // Per season and wanted language: episodes with a file for that language and the episodes counted for it,
        // counted like the season statistics (monitored and aired, or with a file for that language).
        public List<LanguageSlotStatistics> GetStatistics(Series series)
        {
            var result = new List<LanguageSlotStatistics>();

            if (series == null || !series.IsMultiLanguage())
            {
                return result;
            }

            var wanted = LanguageSlotHelper.GetWantedLanguages(series);
            var episodes = _episodeRepository.GetEpisodes(series.Id);
            var status = GetStatus(series, episodes);
            var now = DateTime.UtcNow;

            foreach (var season in episodes.GroupBy(e => e.SeasonNumber).OrderBy(g => g.Key))
            {
                foreach (var language in wanted)
                {
                    var stats = new LanguageSlotStatistics { SeasonNumber = season.Key, Language = language };

                    foreach (var episode in season)
                    {
                        var filled = status.TryGetValue(episode.Id, out var episodeStatus) && episodeStatus.Filled.Contains(language);
                        var aired = episode.AirDateUtc.HasValue && episode.AirDateUtc.Value <= now;

                        if (filled)
                        {
                            stats.EpisodeFileCount++;
                        }

                        if (filled || (episode.Monitored && aired))
                        {
                            stats.EpisodeCount++;
                        }
                    }

                    result.Add(stats);
                }
            }

            return result;
        }

        public Dictionary<int, List<LanguageSlotStatistics>> GetStatistics()
        {
            return GetMultiLanguageSeries().ToDictionary(s => s.Id, GetStatistics);
        }

        // Episodes that have a (primary) file but miss a file for at least one wanted language.
        // Episodes without any file are already found by EpisodeFileId = 0.
        public List<int> GetEpisodeIdsWithMissingSlots()
        {
            var result = new List<int>();

            foreach (var series in GetMultiLanguageSeries())
            {
                var episodes = _episodeRepository.GetEpisodes(series.Id).Where(e => e.EpisodeFileId > 0).ToList();

                result.AddRange(GetStatus(series, episodes).Values.Where(s => s.Missing.Any()).Select(s => s.EpisodeId));
            }

            return result;
        }

        // A slot is below cutoff when none of the files filling it has a quality at or above the cutoff.
        public LanguageSlotCutoff GetCutoffUnmet(List<QualitiesBelowCutoff> qualitiesBelowCutoff)
        {
            var result = new LanguageSlotCutoff();

            foreach (var series in GetMultiLanguageSeries())
            {
                result.SeriesIds.Add(series.Id);

                var belowCutoff = qualitiesBelowCutoff.Where(q => q.ProfileId == series.QualityProfileId)
                                                      .SelectMany(q => q.QualityIds)
                                                      .ToHashSet();

                if (!belowCutoff.Any())
                {
                    continue;
                }

                var episodes = _episodeRepository.GetEpisodes(series.Id).Where(e => e.EpisodeFileId > 0).ToList();
                var filesByEpisode = GetFilesByEpisode(series, episodes);

                foreach (var episode in episodes)
                {
                    var files = filesByEpisode[episode.Id];
                    var slots = files.SelectMany(f => LanguageSlotHelper.GetSlots(series, f)).Distinct();

                    var anySlotBelowCutoff = slots.Any(slot => files.Where(f => LanguageSlotHelper.GetSlots(series, f).Contains(slot))
                                                                    .All(f => belowCutoff.Contains(f.Quality.Quality.Id)));

                    if (anySlotBelowCutoff)
                    {
                        result.EpisodeIds.Add(episode.Id);
                    }
                }
            }

            return result;
        }

        private List<Series> GetMultiLanguageSeries()
        {
            return _seriesRepository.GetWithWantedLanguages().Where(s => s.IsMultiLanguage()).ToList();
        }

        private Dictionary<int, List<EpisodeFile>> GetFilesByEpisode(Series series, List<Episode> episodes)
        {
            var files = _mediaFileRepository.GetFilesBySeries(series.Id).ToDictionary(f => f.Id);
            var links = _additionalEpisodeFileRepository.GetBySeries(series.Id).ToLookup(l => l.EpisodeId);
            var result = new Dictionary<int, List<EpisodeFile>>();

            foreach (var episode in episodes)
            {
                var ids = new List<int>();

                if (episode.EpisodeFileId > 0)
                {
                    ids.Add(episode.EpisodeFileId);
                }

                ids.AddRange(links[episode.Id].Select(l => l.EpisodeFileId));

                result[episode.Id] = ids.Distinct().Where(files.ContainsKey).Select(id => files[id]).ToList();
            }

            return result;
        }
    }
}
