using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class LanguageSlotStatusServiceFixture : CoreTest<LanguageSlotStatusService>
    {
        private Series _series;
        private List<Episode> _episodes;
        private List<EpisodeFile> _files;
        private List<AdditionalEpisodeFile> _links;

        [SetUp]
        public void Setup()
        {
            _series = new Series
            {
                Id = 1,
                QualityProfileId = 7,
                OriginalLanguage = Language.English,
                WantedLanguages = new List<Language> { Language.English, Language.Danish }
            };

            _episodes = new List<Episode>
            {
                new() { Id = 10, SeriesId = 1, EpisodeFileId = 1 },
                new() { Id = 11, SeriesId = 1, EpisodeFileId = 3 },
                new() { Id = 12, SeriesId = 1, EpisodeFileId = 0 }
            };

            _files = new List<EpisodeFile>
            {
                new() { Id = 1, SeriesId = 1, Quality = new QualityModel(Quality.Bluray1080p), Languages = new List<Language> { Language.English } },
                new() { Id = 2, SeriesId = 1, Quality = new QualityModel(Quality.SDTV), Languages = new List<Language> { Language.Danish } },
                new() { Id = 3, SeriesId = 1, Quality = new QualityModel(Quality.Bluray1080p), Languages = new List<Language> { Language.English } }
            };

            _links = new List<AdditionalEpisodeFile>
            {
                new() { SeriesId = 1, EpisodeId = 10, EpisodeFileId = 2 }
            };

            Mocker.GetMock<ISeriesRepository>().Setup(s => s.GetWithWantedLanguages()).Returns(() => new List<Series> { _series });
            Mocker.GetMock<IEpisodeRepository>().Setup(s => s.GetEpisodes(1)).Returns(() => _episodes);
            Mocker.GetMock<IMediaFileRepository>().Setup(s => s.GetFilesBySeries(1)).Returns(() => _files);
            Mocker.GetMock<IAdditionalEpisodeFileRepository>().Setup(s => s.GetBySeries(1)).Returns(() => _links);
        }

        [Test]
        public void should_report_filled_and_missing_slots()
        {
            var status = Subject.GetStatus(_series, _episodes);

            status[10].Missing.Should().BeEmpty();
            status[10].Filled.Should().Equal(Language.English, Language.Danish);
            status[11].Missing.Should().Equal(Language.Danish);
            status[12].Missing.Should().Equal(Language.English, Language.Danish);
        }

        [Test]
        public void should_return_no_status_for_single_language_series()
        {
            _series.WantedLanguages = new List<Language> { Language.English };

            Subject.GetStatus(_series, _episodes).Should().BeEmpty();
        }

        [Test]
        public void should_return_episodes_with_file_that_miss_a_slot()
        {
            Subject.GetEpisodeIdsWithMissingSlots().Should().Equal(11);
        }

        [Test]
        public void should_ignore_series_that_are_not_multi_language()
        {
            _series.WantedLanguages = new List<Language> { Language.Danish };

            Subject.GetEpisodeIdsWithMissingSlots().Should().BeEmpty();
        }

        [Test]
        public void should_return_episodes_with_a_slot_below_cutoff()
        {
            var below = new List<QualitiesBelowCutoff> { new(7, new[] { Quality.SDTV.Id }) };

            var result = Subject.GetCutoffUnmet(below);

            result.SeriesIds.Should().Equal(1);
            result.EpisodeIds.Should().Equal(10);
        }

        [Test]
        public void should_not_count_slot_below_cutoff_when_another_file_for_it_meets_cutoff()
        {
            _files[2].Languages = new List<Language> { Language.English, Language.Danish };
            _links.Add(new AdditionalEpisodeFile { SeriesId = 1, EpisodeId = 10, EpisodeFileId = 3 });

            var below = new List<QualitiesBelowCutoff> { new(7, new[] { Quality.SDTV.Id }) };

            Subject.GetCutoffUnmet(below).EpisodeIds.Should().BeEmpty();
        }

        [Test]
        public void should_count_episode_files_per_wanted_language_and_season()
        {
            var aired = DateTime.UtcNow.AddDays(-7);

            _episodes[0].SeasonNumber = 1;
            _episodes[0].Monitored = true;
            _episodes[0].AirDateUtc = aired;
            _episodes[1].SeasonNumber = 1;
            _episodes[1].Monitored = true;
            _episodes[1].AirDateUtc = aired;
            _episodes[2].SeasonNumber = 2;
            _episodes[2].Monitored = true;
            _episodes[2].AirDateUtc = aired;

            var result = Subject.GetStatistics(_series);

            result.Should().HaveCount(4);

            var seasonOne = result.Where(s => s.SeasonNumber == 1).ToList();
            seasonOne.Select(s => s.Language).Should().Equal(Language.English, Language.Danish);
            seasonOne.Single(s => s.Language == Language.English).EpisodeFileCount.Should().Be(2);
            seasonOne.Single(s => s.Language == Language.English).EpisodeCount.Should().Be(2);
            seasonOne.Single(s => s.Language == Language.Danish).EpisodeFileCount.Should().Be(1);
            seasonOne.Single(s => s.Language == Language.Danish).EpisodeCount.Should().Be(2);

            var seasonTwo = result.Where(s => s.SeasonNumber == 2).ToList();
            seasonTwo.Should().OnlyContain(s => s.EpisodeFileCount == 0 && s.EpisodeCount == 1);
        }

        [Test]
        public void should_not_count_unmonitored_or_unaired_episodes_without_a_file_for_the_language()
        {
            _episodes[1].Monitored = false;
            _episodes[1].AirDateUtc = DateTime.UtcNow.AddDays(-7);
            _episodes[2].Monitored = true;
            _episodes[2].AirDateUtc = DateTime.UtcNow.AddDays(7);

            var result = Subject.GetStatistics(_series);

            // Episode 10 has both languages, episode 11 only English (counted for English because it has the file)
            result.Single(s => s.Language == Language.English).EpisodeCount.Should().Be(2);
            result.Single(s => s.Language == Language.Danish).EpisodeCount.Should().Be(1);
        }

        [Test]
        public void should_return_no_statistics_for_single_language_series()
        {
            _series.WantedLanguages = new List<Language> { Language.English };

            Subject.GetStatistics(_series).Should().BeEmpty();
            Subject.GetStatistics().Should().BeEmpty();
        }

        [Test]
        public void should_return_statistics_by_series_for_multi_language_series()
        {
            var result = Subject.GetStatistics();

            result.Keys.Should().Equal(1);
            result[1].Select(s => s.Language).Should().Equal(Language.English, Language.Danish);
        }
    }
}
