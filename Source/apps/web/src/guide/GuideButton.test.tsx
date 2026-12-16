import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';

import { App } from '../App.js';
import { labels } from '../labels.js';
import { apiError, fakeApi, HERY, meFor, ok } from '../test/fake-api.js';

describe('guide inside the application (T-107)', () => {
  it('opens at the chapter of the active role, over the work in progress', async () => {
    fakeApi({ 'GET /auth/me': ok(meFor({ user: HERY, activeRole: 'cashier' })) });
    render(<App />);
    const work = await screen.findByRole('heading', { name: labels.workspaces.cashier.title });

    fireEvent.click(screen.getByRole('button', { name: labels.guide.open }));
    expect(screen.getByTitle(labels.guide.title)).toHaveAttribute('src', '/guide.html#caisse');
    expect(work).toBeInTheDocument();

    fireEvent.click(screen.getByRole('button', { name: labels.guide.close }));
    expect(screen.queryByTitle(labels.guide.title)).not.toBeInTheDocument();
  });

  it('counts reading as activity, so the session does not lock (RG-USR-03)', async () => {
    fakeApi({ 'GET /auth/me': ok(meFor({ user: HERY, activeRole: 'cashier' })) });
    render(<App />);
    fireEvent.click(await screen.findByRole('button', { name: labels.guide.open }));
    const frame = screen.getByTitle<HTMLIFrameElement>(labels.guide.title);
    fireEvent.load(frame);

    const active = vi.fn();
    window.addEventListener('pointerdown', active, { once: true });
    frame.contentWindow?.dispatchEvent(new Event('pointerdown'));
    expect(active).toHaveBeenCalledOnce();
  });

  it('is offered before signing in, at the first chapter', async () => {
    fakeApi({ 'GET /auth/me': apiError(401, 'AUTH_REQUIRED') });
    render(<App />);
    fireEvent.click(await screen.findByRole('button', { name: labels.guide.openFromLogin }));
    expect(screen.getByTitle(labels.guide.title)).toHaveAttribute('src', '/guide.html#connexion');
  });
});
