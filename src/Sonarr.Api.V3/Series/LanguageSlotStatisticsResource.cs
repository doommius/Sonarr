using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;

namespace Sonarr.Api.V3.Series
{
    public class LanguageSlotStatisticsResource
    {
        public Language Language { get; set; }
        public int EpisodeFileCount { get; set; }
        public int EpisodeCount { get; set; }

        public decimal PercentOfEpisodes
        {
            get
            {
                if (EpisodeCount == 0)
                {
                    return 0;
                }

                return (decimal)EpisodeFileCount / (decimal)EpisodeCount * 100;
            }
        }
    }

    public static class LanguageSlotStatisticsResourceMapper
    {
        public static List<LanguageSlotStatisticsResource> ToResource(this List<LanguageSlotStatistics> models)
        {
            return models?.Select(m => new LanguageSlotStatisticsResource
            {
                Language = m.Language,
                EpisodeFileCount = m.EpisodeFileCount,
                EpisodeCount = m.EpisodeCount
            }).ToList();
        }
    }
}
