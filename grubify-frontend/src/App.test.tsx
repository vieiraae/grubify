import React from 'react';
import { fireEvent, render, screen } from '@testing-library/react';
import App from './App';

jest.mock('./pages/HomePage', () => () => null);
jest.mock('./pages/RestaurantPage', () => () => null);
jest.mock('./pages/CartPage', () => () => null);
jest.mock('./pages/CheckoutPage', () => () => null);
jest.mock('./pages/OrderTrackingPage', () => () => null);
jest.mock('./pages/DealsPage', () => () => null);

const originalThemeToggleFlag = process.env.REACT_APP_THEME_TOGGLE_ENABLED;

afterEach(() => {
  if (originalThemeToggleFlag === undefined) {
    delete process.env.REACT_APP_THEME_TOGGLE_ENABLED;
  } else {
    process.env.REACT_APP_THEME_TOGGLE_ENABLED = originalThemeToggleFlag;
  }
  window.grubifyConfig = { themeToggleEnabled: false };
});

test('keeps the existing light theme when the feature flag is disabled', () => {
  delete process.env.REACT_APP_THEME_TOGGLE_ENABLED;
  window.grubifyConfig = { themeToggleEnabled: false };

  render(<App />);

  expect(screen.queryByRole('button', { name: 'Switch to dark mode' })).not.toBeInTheDocument();
});

test('allows switching between light and dark themes when enabled', () => {
  delete process.env.REACT_APP_THEME_TOGGLE_ENABLED;
  window.grubifyConfig = { themeToggleEnabled: true };

  render(<App />);

  const toggle = screen.getByRole('button', { name: 'Switch to dark mode' });
  expect(toggle).toHaveAttribute('aria-pressed', 'false');

  fireEvent.click(toggle);

  expect(screen.getByRole('button', { name: 'Switch to light mode' })).toHaveAttribute(
    'aria-pressed',
    'true'
  );
});
