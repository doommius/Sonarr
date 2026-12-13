using System.Collections.Generic;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.Profiles.Qualities;
using NzbDrone.Core.SeriesStats;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.SeriesStatsTests
{
    [TestFixture]
    public class SeriesStatisticsServiceFixture : CoreTest<SeriesStatisticsService>
    {
        private Series _series;
        private List<SeasonStatistics> _seasonStatistics;
        private List<LanguageSlotStatistics> _languageSlots;

        [SetUp]
        public void Setup()
        {
            _series = new Series { Id = 1, QualityProfileId = 1 };

            _seasonStatistics = new List<SeasonStatistics>
            {
                new() { SeriesId = 1, SeasonNumber = 1, EpisodeFileCount = 3, EpisodeCount = 4 },
                new() { SeriesId = 1, SeasonNumber = 2, EpisodeFileCount = 1, EpisodeCount = 2 }
            };

            _languageSlots = new List<LanguageSlotStatistics>
            {
                new() { SeasonNumber = 1, Language = Language.English, EpisodeFileCount = 3, EpisodeCount = 4 },
                new() { SeasonNumber = 1, Language = Language.Danish, EpisodeFileCount = 1, EpisodeCount = 4 },
                new() { SeasonNumber = 2, Language = Language.English, EpisodeFileCount = 1, EpisodeCount = 2 },
                new() { SeasonNumber = 2, Language = Language.Danish, EpisodeFileCount = 0, EpisodeCount = 2 }
            };

            Mocker.GetMock<ISeriesStatisticsRepository>().Setup(s => s.SeriesStatistics()).Returns(() => _seasonStatistics);
            Mocker.GetMock<ISeriesStatisticsRepository>().Setup(s => s.SeriesStatistics(1)).Returns(() => _seasonStatistics);
            Mocker.GetMock<ISeriesService>().Setup(s => s.GetAllSeriesQualityProfiles()).Returns(new Dictionary<int, int> { { 1, 1 } });
            Mocker.GetMock<ISeriesService>().Setup(s => s.GetSeries(1)).Returns(() => _series);
            Mocker.GetMock<IQualityProfileService>().Setup(s => s.All()).Returns(new List<QualityProfile>());
            Mocker.GetMock<ILanguageSlotStatusService>().Setup(s => s.GetStatistics(_series)).Returns(() => _languageSlots);
            Mocker.GetMock<ILanguageSlotStatusService>().Setup(s => s.GetStatistics()).Returns(() => new Dictionary<int, List<LanguageSlotStatistics>> { { 1, _languageSlots } });
        }

        private void AssertLanguageSlots(SeriesStatistics stats)
        {
            // Totals for existing clients (e.g. request apps reading episodeFileCount) are unchanged
            stats.EpisodeFileCount.Should().Be(4);
            stats.EpisodeCount.Should().Be(6);

            stats.LanguageSlots.Should().HaveCount(2);
            stats.LanguageSlots[0].Language.Should().Be(Language.English);
            stats.LanguageSlots[0].EpisodeFileCount.Should().Be(4);
            stats.LanguageSlots[0].EpisodeCount.Should().Be(6);
            stats.LanguageSlots[1].Language.Should().Be(Language.Danish);
            stats.LanguageSlots[1].EpisodeFileCount.Should().Be(1);
            stats.LanguageSlots[1].EpisodeCount.Should().Be(6);

            stats.SeasonStatistics[0].LanguageSlots.Should().HaveCount(2);
            stats.SeasonStatistics[0].LanguageSlots.Should().OnlyContain(l => l.SeasonNumber == 1);
            stats.SeasonStatistics[1].LanguageSlots.Should().OnlyContain(l => l.SeasonNumber == 2);
        }

        [Test]
        public void should_link_language_slot_statistics_for_single_series()
        {
            AssertLanguageSlots(Subject.SeriesStatistics(1, 1));
        }

        [Test]
        public void should_link_language_slot_statistics_for_all_series()
        {
            var stats = Subject.SeriesStatistics();

            stats.Should().HaveCount(1);
            AssertLanguageSlots(stats[0]);
        }

        [Test]
        public void should_not_set_language_slot_statistics_for_single_language_series()
        {
            Mocker.GetMock<ILanguageSlotStatusService>().Setup(s => s.GetStatistics(_series)).Returns(new List<LanguageSlotStatistics>());
            Mocker.GetMock<ILanguageSlotStatusService>().Setup(s => s.GetStatistics()).Returns(new Dictionary<int, List<LanguageSlotStatistics>>());

            var single = Subject.SeriesStatistics(1, 1);
            var all = Subject.SeriesStatistics();

            single.LanguageSlots.Should().BeNull();
            single.SeasonStatistics.Should().OnlyContain(s => s.LanguageSlots == null);
            all[0].LanguageSlots.Should().BeNull();
        }
    }
}
