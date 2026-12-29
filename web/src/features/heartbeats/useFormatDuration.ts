import { useTranslation } from 'react-i18next';
import { toDuration } from './duration';

/** "1 day", "90 minutes"... */
export function useFormatDuration(): (seconds: number) => string {
  const { t } = useTranslation();
  return (seconds) => {
    const { amount, unit } = toDuration(seconds);
    return t(`heartbeats.duration.${unit}`, { count: amount });
  };
}
