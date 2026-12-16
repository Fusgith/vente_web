import type { TrialStatus } from '@vente-web/shared';
import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';

import { labels } from '../labels.js';
import { fakeApi, ok } from '../test/fake-api.js';
import { trialDaysLeft } from './context.js';
import { TrialGate } from './TrialGate.js';

const text = labels.trial;
const EXPIRES = '2026-11-30T23:59:59+03:00';
const status = (state: TrialStatus['state'], expires: string | null = EXPIRES): TrialStatus => ({
  state,
  expires,
});

const mount = () =>
  render(
    <TrialGate>
      <p>Application ouverte</p>
    </TrialGate>,
  );

describe('the trial gate (T-105, ADR-0012)', () => {
  it('replaces the application by the lock screen once the trial ended', async () => {
    fakeApi({ 'GET /trial': ok(status('ended')) });
    mount();
    expect(await screen.findByText(text.reasons.ended.title)).toBeInTheDocument();
    expect(screen.getByText(text.reasons.ended.todo)).toBeInTheDocument();
    expect(screen.queryByText('Application ouverte')).not.toBeInTheDocument();

    // The unlimited version was installed meanwhile.
    fakeApi({ 'GET /trial': ok(status('unlimited', null)) });
    fireEvent.click(screen.getByRole('button', { name: text.retry }));
    expect(await screen.findByText('Application ouverte')).toBeInTheDocument();
  });

  it.each(['clock', 'altered', 'other-pc-ended'] as const)(
    'says what to do when the server is locked: %s (H83, H85)',
    async (state) => {
      fakeApi({ 'GET /trial': ok(status(state)) });
      mount();
      expect(await screen.findByText(text.reasons[state].todo)).toBeInTheDocument();
    },
  );

  it.each([
    ok(status('running')),
    ok(status('other-pc')),
    ok(status('unlimited', null)),
    'network' as const,
  ])(
    'lets the application through during the trial, unlimited, or when the server is silent',
    async (answer) => {
      fakeApi({ 'GET /trial': answer });
      mount();
      expect(await screen.findByText('Application ouverte')).toBeInTheDocument();
    },
  );

  it('counts the days left only in the last week of a trial (H82)', () => {
    const now = Date.parse('2026-11-25T10:00:00+03:00');
    expect(trialDaysLeft(status('running'), now)).toBe(6);
    expect(trialDaysLeft(status('running', '2026-12-30T23:59:59+03:00'), now)).toBeNull();
    expect(trialDaysLeft(status('unlimited', null), now)).toBeNull();
    expect(trialDaysLeft(status('running', '2026-11-25T18:00:00+03:00'), now)).toBe(1);
  });
});
