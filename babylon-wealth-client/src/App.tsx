import type { ReactNode } from 'react';
import { BrowserRouter, Routes, Route, Navigate, useLocation } from 'react-router-dom';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { AuthProvider, useAuth } from './context/AuthContext';
import { Layout } from './components/Layout';
import { LoginPage } from './pages/Login/LoginPage';
import { RegisterPage } from './pages/Login/RegisterPage';
import { RiverPage } from './pages/River/RiverPage';
import { RealEstatePage } from './pages/RealEstate/RealEstatePage';
import { InsightsPage } from './pages/Insights/InsightsPage';
import { HistoryPage } from './pages/History/HistoryPage';

const queryClient = new QueryClient();

function RequireAuth({ children }: { children: ReactNode }) {
  const { token, isLoading } = useAuth();
  if (isLoading) return null;
  if (!token) return <Navigate to="/login" replace />;
  return <>{children}</>;
}

/** The Today page used to live at /insights. Old links and OAuth returns keep working, query string included. */
function RedirectToToday() {
  const { search } = useLocation();
  return <Navigate to={{ pathname: '/', search }} replace />;
}

function AppRoutes() {
  return (
    <Routes>
      <Route path="/login"    element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route
        element={
          <RequireAuth>
            <Layout />
          </RequireAuth>
        }
      >
        <Route index             element={<InsightsPage />} />
        <Route path="portfolio"  element={<RiverPage />} />
        <Route path="history"    element={<HistoryPage />} />
        <Route path="insights"   element={<RedirectToToday />} />
        <Route path="real-estate" element={<RealEstatePage />} />
        {/* Accounting, Money In/Out, Investing and Projections are hidden for now (code kept); old links land on Today. */}
        <Route path="*" element={<Navigate to="/" replace />} />
      </Route>
    </Routes>
  );
}

export default function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <AuthProvider>
        <BrowserRouter>
          <AppRoutes />
        </BrowserRouter>
      </AuthProvider>
    </QueryClientProvider>
  );
}
