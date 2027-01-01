import AppBar from '@mui/material/AppBar';
import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import Container from '@mui/material/Container';
import Link from '@mui/material/Link';
import Toolbar from '@mui/material/Toolbar';
import Tooltip from '@mui/material/Tooltip';
import Typography from '@mui/material/Typography';
import type { ReactNode } from 'react';
import type { Account } from './auth/auth';

/** The top bar, the content and the footer. */
export function Page({
  account,
  onSignOut,
  children,
}: {
  account?: Account;
  /** Without it, there is no logout button. */
  onSignOut?: () => void;
  children: ReactNode;
}) {
  return (
    <>
      <AppBar
        position="static"
        color="inherit"
        elevation={0}
        sx={{ borderBottom: 1, borderColor: 'divider' }}
      >
        <Container maxWidth="xl">
          <Toolbar
            disableGutters
            sx={{ flexWrap: 'wrap', columnGap: 2, rowGap: 1, py: 1 }}
          >
            <img
              src="/logo.svg"
              alt="Zeichen gegen Mobbing"
              width={36}
              height={36}
            />
            <Typography
              component="h1"
              variant="h6"
              sx={{ flexGrow: 1, fontWeight: 700 }}
            >
              Umfrageauswertung
            </Typography>
            <Box
              sx={{
                display: 'flex',
                alignItems: 'center',
                gap: 2,
                minWidth: 0,
              }}
            >
              {account && (
                <Box sx={{ minWidth: 0, textAlign: { sm: 'right' } }}>
                  <Typography variant="body2" noWrap sx={{ fontWeight: 700 }}>
                    {account.name}
                  </Typography>
                  {account.username !== account.name && (
                    <Typography
                      variant="caption"
                      component="p"
                      noWrap
                      color="textSecondary"
                    >
                      {account.username}
                    </Typography>
                  )}
                </Box>
              )}
              {onSignOut && (
                <Tooltip
                  title="Du wirst auch bei Microsoft abgemeldet."
                  describeChild
                >
                  <Button
                    variant="outlined"
                    onClick={onSignOut}
                    sx={{ flexShrink: 0 }}
                  >
                    Abmelden
                  </Button>
                </Tooltip>
              )}
            </Box>
          </Toolbar>
        </Container>
      </AppBar>
      <Container component="main" maxWidth="xl" sx={{ py: 3 }}>
        {children}
      </Container>
      <Container
        component="footer"
        maxWidth="xl"
        sx={{ display: 'flex', gap: 2, pb: 2 }}
      >
        <Link href="/licenses.txt" variant="caption" color="textSecondary">
          Lizenzen
        </Link>
        <Link
          href={import.meta.env.VITE_IMPRESSUM_URL}
          variant="caption"
          color="textSecondary"
        >
          Impressum
        </Link>
      </Container>
    </>
  );
}
