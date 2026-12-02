import React, { useMemo, useState } from 'react';
import { BrowserRouter as Router, Routes, Route } from 'react-router-dom';
import { ThemeProvider, createTheme } from '@mui/material/styles';
import CssBaseline from '@mui/material/CssBaseline';
import { Container } from '@mui/material';

// Components
import Navbar from './components/Navbar';
import HomePage from './pages/HomePage';
import RestaurantPage from './pages/RestaurantPage';
import CartPage from './pages/CartPage';
import CheckoutPage from './pages/CheckoutPage';
import OrderTrackingPage from './pages/OrderTrackingPage';
import DealsPage from './pages/DealsPage';
import './App.css';

function App() {
  const [themeMode, setThemeMode] = useState<'light' | 'dark'>('light');
  const themeToggleEnabled =
    process.env.REACT_APP_THEME_TOGGLE_ENABLED === 'true' ||
    window.grubifyConfig?.themeToggleEnabled === true;

  const theme = useMemo(
    () =>
      createTheme({
        palette: {
          mode: themeMode,
          primary: {
            main: '#FF6B35',
            light: '#FF8A65',
            dark: '#E65100',
          },
          secondary: {
            main: '#4CAF50',
            light: '#81C784',
            dark: '#388E3C',
          },
          background:
            themeMode === 'dark'
              ? {
                  default: '#121212',
                  paper: '#1E1E1E',
                }
              : {
                  default: '#F5F5F5',
                  paper: '#FFFFFF',
                },
        },
        typography: {
          fontFamily: '"Roboto", "Helvetica", "Arial", sans-serif',
          h1: {
            fontSize: '3rem',
            fontWeight: 700,
          },
          h2: {
            fontSize: '2.5rem',
            fontWeight: 600,
          },
          h3: {
            fontSize: '2rem',
            fontWeight: 600,
          },
        },
        shape: {
          borderRadius: 12,
        },
      }),
    [themeMode]
  );

  const toggleTheme = () => {
    setThemeMode((currentMode) => (currentMode === 'light' ? 'dark' : 'light'));
  };

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Router>
        <div className="App">
          <Navbar
            themeMode={themeMode}
            onToggleTheme={toggleTheme}
            showThemeToggle={themeToggleEnabled}
          />
          <Container maxWidth="xl" sx={{ mt: 3, mb: 3 }}>
            <Routes>
              <Route path="/" element={<HomePage />} />
              <Route path="/restaurant/:id" element={<RestaurantPage />} />
              <Route path="/cart" element={<CartPage />} />
              <Route path="/checkout" element={<CheckoutPage />} />
              <Route path="/order-tracking/:orderId" element={<OrderTrackingPage />} />
              <Route path="/deals" element={<DealsPage />} />
            </Routes>
          </Container>
        </div>
      </Router>
    </ThemeProvider>
  );
}

export default App;
