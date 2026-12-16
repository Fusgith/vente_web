/**
 * The last day (YYYY-MM-DD, included) of a trial version, or null for the unlimited one
 * (ADR-0012). dist.mjs writes it into this module's built file in each package; null here, so
 * development and the tests never lock.
 */
export const TRIAL_LAST_DAY: string | null = null;
