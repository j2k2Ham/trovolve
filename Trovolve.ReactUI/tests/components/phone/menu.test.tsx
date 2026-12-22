import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import React from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { PhoneMenu } from '../../../components/phone/PhoneMenu';
import { frame, inFrame } from './frame';

const calls = { onTheme: vi.fn(), onClose: vi.fn(), onSettings: vi.fn(), onSupport: vi.fn(), onHelp: vi.fn(), onAbout: vi.fn() };

beforeEach(() => Object.values(calls).forEach(f => f.mockReset()));

/** A button for the menu to stand by, at the height given on a screen 800 pixels high. */
function button(top: number) {
  const b = document.createElement('button');
  b.getBoundingClientRect = () => ({ top, bottom: top + 40, left: 300, right: 340, width: 40, height: 40, x: 300, y: top, toJSON: () => ({}) });
  return b;
}

const menu = () => screen.getByRole('menu', { name: 'Menu' });

describe("the phone's menu", () => {
  it('drops from its button with the theme first, focused, and Settings, Support, Help and About, each putting it away', async () => {
    vi.stubGlobal('innerHeight', 800);
    vi.stubGlobal('innerWidth', 400);
    inFrame(<PhoneMenu from={button(40)} theme="auto" errorCount={0} {...calls} />);
    expect(menu()).toHaveStyle({ top: '86px', right: '60px' });
    expect(within(menu()).getAllByRole('menuitem').map(m => m.textContent)).toEqual(['ThemeAuto', 'Settings', 'Support', 'Help', 'About Trovolve']);
    expect(within(menu()).getByRole('menuitem', { name: /^Theme/ })).toHaveFocus();
    for (const [item, call] of [['Settings', calls.onSettings], ['Support', calls.onSupport], ['Help', calls.onHelp], ['About Trovolve', calls.onAbout]] as const) {
      await userEvent.click(within(menu()).getByRole('menuitem', { name: item }));
      expect(call).toHaveBeenCalledOnce();
    }
    expect(calls.onClose).toHaveBeenCalledTimes(4);
  });

  it('opens the themes beneath Theme, the one chosen ticked, and chooses one', async () => {
    inFrame(<PhoneMenu from={button(40)} theme="dark" errorCount={0} {...calls} />);
    const theme = within(menu()).getByRole('menuitem', { name: /^Theme/ });
    expect(theme).toHaveTextContent('ThemeDark');
    expect(theme).toHaveAttribute('aria-expanded', 'false');
    await userEvent.click(theme);
    expect(theme).toHaveAttribute('aria-expanded', 'true');
    const themes = within(menu()).getByRole('group', { name: 'Theme' });
    expect(within(themes).getAllByRole('menuitemradio').map(r => [r.textContent, r.getAttribute('aria-checked')])).toEqual([['Dark', 'true'], ['Light', 'false'], ['Auto', 'false']]);
    await userEvent.click(theme);
    expect(within(menu()).queryByRole('group', { name: 'Theme' })).not.toBeInTheDocument();
    await userEvent.click(theme);
    await userEvent.click(within(menu()).getByRole('menuitemradio', { name: 'Light' }));
    expect(calls.onTheme).toHaveBeenCalledExactlyOnceWith('light');
    expect(calls.onClose).toHaveBeenCalledOnce();
  });

  it('rises from a button low on the screen, says the errors beside Support, and offers Scan again and the bin in Android\'s words', async () => {
    vi.stubGlobal('innerHeight', 800);
    const onScanAgain = vi.fn(), onMoveRemoved = vi.fn();
    const { again } = inFrame(<PhoneMenu from={button(700)} theme="light" errorCount={1} onScanAgain={onScanAgain} onMoveRemoved={onMoveRemoved} {...calls} />, frame('android'));
    expect(menu()).toHaveStyle({ bottom: '108px', left: '300px' });
    expect(within(menu()).getByRole('menuitem', { name: /^Support/ })).toHaveTextContent('Support1 error');
    await userEvent.click(within(menu()).getByRole('menuitem', { name: 'Scan again' }));
    await userEvent.click(within(menu()).getByRole('menuitem', { name: 'Move to the bin…' }));
    expect([onScanAgain.mock.calls.length, onMoveRemoved.mock.calls.length]).toEqual([1, 1]);
    again(<PhoneMenu from={button(700)} theme="light" errorCount={1200} {...calls} />);
    expect(within(menu()).getByRole('menuitem', { name: /^Support/ })).toHaveTextContent('Support1,200 errors');
  });

  it('goes away by Escape or a tap outside it', async () => {
    inFrame(<PhoneMenu from={button(40)} theme="auto" errorCount={0} {...calls} />);
    await userEvent.keyboard('a');
    expect(calls.onClose).not.toHaveBeenCalled();
    await userEvent.keyboard('{Escape}');
    expect(calls.onClose).toHaveBeenCalledOnce();
    await userEvent.click(menu().parentElement!);
    expect(calls.onClose).toHaveBeenCalledTimes(2);
  });
});
