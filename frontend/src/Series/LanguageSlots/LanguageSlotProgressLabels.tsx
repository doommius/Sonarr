import React from 'react';
import Label from 'Components/Label';
import { icons, kinds, sizes } from 'Helpers/Props';
import { Kind } from 'Helpers/Props/kinds';
import { LanguageSlotStatistics } from 'Series/Series';
import translate from 'Utilities/String/translate';

function getKind(
  monitored: boolean,
  episodeFileCount: number,
  episodeCount: number
) {
  if (episodeFileCount === episodeCount && episodeCount > 0) {
    return kinds.SUCCESS;
  }

  if (!monitored) {
    return kinds.WARNING;
  }

  if (episodeCount === 0) {
    return kinds.DEFAULT;
  }

  return kinds.DANGER;
}

function getIcon(kind: Kind) {
  switch (kind) {
    case kinds.SUCCESS:
      return icons.CHECK;
    case kinds.WARNING:
      return icons.UNMONITORED;
    case kinds.DEFAULT:
      return icons.NOT_AIRED;
    default:
      return icons.MISSING;
  }
}

interface LanguageSlotProgressLabelsProps {
  className: string;
  monitored: boolean;
  languageSlots?: LanguageSlotStatistics[];
}

// Episode file counts per wanted language, shown next to the overall
// progress for series that keep one file per language.
function LanguageSlotProgressLabels({
  className,
  monitored,
  languageSlots,
}: LanguageSlotProgressLabelsProps) {
  if (!languageSlots?.length) {
    return null;
  }

  return (
    <>
      {languageSlots.map(({ language, episodeFileCount, episodeCount }) => {
        const kind = getKind(monitored, episodeFileCount, episodeCount);

        return (
          <Label
            key={language.id}
            className={className}
            kind={kind}
            size={sizes.LARGE}
            icon={getIcon(kind)}
            title={translate('LanguageSlotProgress', {
              language: language.name,
              episodeFileCount,
              episodeCount,
            })}
          >
            <span>
              {language.name} {episodeFileCount} / {episodeCount}
            </span>
          </Label>
        );
      })}
    </>
  );
}

export default LanguageSlotProgressLabels;
