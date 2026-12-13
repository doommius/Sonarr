using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.SeriesStats
{
    public interface ISeriesStatisticsService
    {
        List<SeriesStatistics> SeriesStatistics();
        SeriesStatistics SeriesStatistics(int seriesId, int qualityProfileId);
    }

    public class SeriesStatisticsService : ISeriesStatisticsService
    {
        private readonly ISeriesStatisticsRepository _seriesStatisticsRepository;
        private readonly ISeriesService _seriesService;
        private readonly IQualityProfileService _qualityProfileService;
        private readonly ILanguageSlotStatusService _languageSlotStatusService;

        public SeriesStatisticsService(ISeriesStatisticsRepository seriesStatisticsRepository,
                                       ISeriesService seriesService,
                                       IQualityProfileService qualityProfileService,
                                       ILanguageSlotStatusService languageSlotStatusService)
        {
            _languageSlotStatusService = languageSlotStatusService;
            _seriesStatisticsRepository = seriesStatisticsRepository;
            _seriesService = seriesService;
            _qualityProfileService = qualityProfileService;
        }

        public List<SeriesStatistics> SeriesStatistics()
        {
            var seasonStatistics = _seriesStatisticsRepository.SeriesStatistics();
            var seriesProfiles = _seriesService.GetAllSeriesQualityProfiles();
            var profiles = _qualityProfileService.All().ToDictionary(p => p.Id);
            var languageSlots = _languageSlotStatusService.GetStatistics() ?? new Dictionary<int, List<LanguageSlotStatistics>>();

            return seasonStatistics
                .GroupBy(s => s.SeriesId)
                .Select(s =>
                {
                    var profileId = seriesProfiles.GetValueOrDefault(s.Key);
                    profiles.TryGetValue(profileId, out var profile);
                    return MapSeriesStatistics(s.ToList(), profile, languageSlots.GetValueOrDefault(s.Key));
                })
                .ToList();
        }

        public SeriesStatistics SeriesStatistics(int seriesId, int qualityProfileId)
        {
            var stats = _seriesStatisticsRepository.SeriesStatistics(seriesId);

            if (stats == null || stats.Count == 0)
            {
                return new SeriesStatistics();
            }

            var profile = _qualityProfileService.Get(qualityProfileId);
            var languageSlots = _languageSlotStatusService.GetStatistics(_seriesService.GetSeries(seriesId));

            return MapSeriesStatistics(stats, profile, languageSlots);
        }

        private SeriesStatistics MapSeriesStatistics(List<SeasonStatistics> seasonStatistics, QualityProfile profile, List<LanguageSlotStatistics> languageSlots)
        {
            var seriesStatistics = new SeriesStatistics
            {
                SeasonStatistics = seasonStatistics,
                SeriesId = seasonStatistics.First().SeriesId,
                EpisodeFileCount = seasonStatistics.Sum(s => s.EpisodeFileCount),
                EpisodeCount = seasonStatistics.Sum(s => s.EpisodeCount),
                TotalEpisodeCount = seasonStatistics.Sum(s => s.TotalEpisodeCount),
                MonitoredEpisodeCount = seasonStatistics.Sum(s => s.MonitoredEpisodeCount),
                SizeOnDisk = seasonStatistics.Sum(s => s.SizeOnDisk),
                ReleaseGroups = seasonStatistics.SelectMany(s => s.ReleaseGroups).Distinct().ToList(),
                ReleaseTypes = seasonStatistics.SelectMany(s => s.ReleaseTypes).Distinct().OrderBy(s => s).ToList(),
                EpisodeFileQualities = SortQualities(seasonStatistics.SelectMany(s => s.EpisodeFileQualities).Distinct().ToList(), profile)
            };

            var nextAiring = seasonStatistics.Where(s => s.NextAiring != null).MinBy(s => s.NextAiring);
            var previousAiring = seasonStatistics.Where(s => s.PreviousAiring != null).MaxBy(s => s.PreviousAiring);
            var lastAired = seasonStatistics.Where(s => s.SeasonNumber > 0 && s.LastAired != null).MaxBy(s => s.LastAired);

            seriesStatistics.NextAiring = nextAiring?.NextAiring;
            seriesStatistics.PreviousAiring = previousAiring?.PreviousAiring;
            seriesStatistics.LastAired = lastAired?.LastAired;

            LinkLanguageSlots(seriesStatistics, languageSlots);

            return seriesStatistics;
        }

        private static void LinkLanguageSlots(SeriesStatistics seriesStatistics, List<LanguageSlotStatistics> languageSlots)
        {
            if (languageSlots == null || languageSlots.Count == 0)
            {
                return;
            }

            foreach (var season in seriesStatistics.SeasonStatistics)
            {
                season.LanguageSlots = languageSlots.Where(l => l.SeasonNumber == season.SeasonNumber).ToList();
            }

            // Same seasons as the series totals above, which also include specials
            seriesStatistics.LanguageSlots = languageSlots
                .GroupBy(l => l.Language)
                .Select(g => new LanguageSlotStatistics
                {
                    Language = g.Key,
                    EpisodeFileCount = g.Sum(l => l.EpisodeFileCount),
                    EpisodeCount = g.Sum(l => l.EpisodeCount)
                })
                .ToList();
        }

        private static List<Quality> SortQualities(List<Quality> qualities, QualityProfile profile)
        {
            if (profile == null)
            {
                return qualities;
            }

            return qualities.OrderBy(q => profile.GetIndex(q.Id).Index).ToList();
        }
    }
}
