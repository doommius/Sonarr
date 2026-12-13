import Language from 'Language/Language';
import Series from './Series';

// Language id used by the backend for "Original" (resolved to the series' original language)
const ORIGINAL_LANGUAGE_ID = -2;

export function getWantedLanguages(
  series: Pick<Series, 'wantedLanguages' | 'originalLanguage'>
): Language[] {
  const { wantedLanguages = [], originalLanguage } = series;
  const result: Language[] = [];

  wantedLanguages.forEach((language) => {
    const resolved =
      language?.id === ORIGINAL_LANGUAGE_ID ? originalLanguage : language;

    if (
      resolved &&
      resolved.id > 0 &&
      !result.some((l) => l.id === resolved.id)
    ) {
      result.push(resolved);
    }
  });

  return result;
}

export function getWantedLanguageNames(
  series: Pick<Series, 'wantedLanguages' | 'originalLanguage'>
): string {
  return getWantedLanguages(series)
    .map((language) => language.name)
    .join(', ');
}

// Language slots (one file per language) are only on with two or more wanted languages
export function isMultiLanguage(
  series: Pick<Series, 'wantedLanguages' | 'originalLanguage'>
): boolean {
  return getWantedLanguages(series).length > 1;
}
