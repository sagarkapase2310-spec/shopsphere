import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import './index.css';
import App from './App.tsx';
import AuthProvider from './features/auth/AuthProvider';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    {/* BrowserRouter makes page navigation (React Router) work */}
    <BrowserRouter>
      {/* AuthProvider keeps the logged-in user for the whole app */}
      <AuthProvider>
        <App />
      </AuthProvider>
    </BrowserRouter>
  </StrictMode>,
);
