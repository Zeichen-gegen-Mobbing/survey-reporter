import Box from '@mui/material/Box';
import CssBaseline from '@mui/material/CssBaseline';
import { useCallback, useMemo } from 'react';
import { BrowserRouter, Route, Routes } from 'react-router';
import { createApiClient, type ApiClient } from './api/client';
import type { Auth } from './auth/auth';
import { SignIn } from './auth/SignIn';
import { Classes } from './classes/Classes';
import { SurveyData } from './classes/SurveyData';
import { Report } from './report/Report';
import { reportPage } from './report/reportPath';

export function App({ auth, client }: { auth: Auth; client?: ApiClient }) {
  const api = useMemo(
    () =>
      client ??
      createApiClient(undefined, undefined, () => auth.getAccessToken()),
    [auth, client],
  );
  const loadClasses = useCallback(() => api.GET('/classes'), [api]);

  return (
    <Box component="main" sx={{ px: 3, pb: 3 }}>
      <CssBaseline />
      <h1>Umfrageauswertung</h1>
      <SignIn auth={auth}>
        {(account) => (
          // Outside the routes: all pages share the data, which is loaded once and kept only in memory (NFR-21).
          <SurveyData request={loadClasses} username={account.username}>
            {(classes) => (
              <BrowserRouter>
                <Routes>
                  <Route
                    path={reportPage}
                    element={<Report classes={classes} />}
                  />
                  <Route path="*" element={<Classes classes={classes} />} />
                </Routes>
              </BrowserRouter>
            )}
          </SurveyData>
        )}
      </SignIn>
    </Box>
  );
}
