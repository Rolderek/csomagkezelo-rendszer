import { Box, Button, Container, Stack, Typography } from "@mui/material";
import { Link, useLocation } from "react-router";
import { useAuth } from "../provider/AuthContext";
import { allPages } from "../pages/pages";
import { roleLabels } from "../utils/display";

export default function Navigation() {
  const { user, isAuthenticated, hasSession, logOut } = useAuth();
  const location = useLocation();
  const role = isAuthenticated ? user.role : "Guest";
  return (
    <Box component="header" sx={{
      color: "#fff3fa",
      bgcolor: "#321941",
      backgroundImage: "linear-gradient(112deg, #271538, #492052 62%, #792955)",
      borderBottom: "3px solid #d43e86",
      "--focus-ring": "#ffd1ed",
    }}>
      <Container maxWidth="xl" sx={{ py: { xs: 1.5, sm: 2 } }}>
        <Stack direction="row" sx={{ alignItems: "center", flexWrap: "wrap", gap: 1.5 }}>
          <Box component={Link} to="/" aria-label="Grand Package Delivery – Kezdőlap" sx={{ display: "flex", alignItems: "center", gap: 1, color: "inherit", textDecoration: "none" }}>
            <Box component="img" src="/grand-package-delivery-logo.png" alt="" sx={{ width: { xs: 68, sm: 84 }, height: { xs: 45, sm: 56 }, objectFit: "contain" }} />
            <Typography component="span" sx={{ fontSize: "1.25rem", fontWeight: 700, letterSpacing: ".06em" }}>GPD</Typography>
          </Box>
          <Typography variant="body2" sx={{ color: "#f2d9ec", flex: { xs: 1, sm: "0 1 auto" }, minWidth: 0, overflowWrap: "anywhere" }}>{isAuthenticated ? `${user.firstName || user.userName || "Felhasználó"} – ${roleLabels[role] || role}` : "Vendég"}</Typography>
          {hasSession && <Button onClick={logOut} size="small" sx={{ color: "inherit", flexShrink: 0, ml: "auto" }}>Kijelentkezés</Button>}
        </Stack>
        <Stack component="nav" aria-label="Fő navigáció" direction="row" sx={{ flexWrap: "wrap", gap: 1, mt: 1.25 }}>
          {allPages.filter((page) => page.showInNavbar && page.roles.includes(role)).map((page) => {
            const active = location.pathname === page.path;
            return (
              <Button key={page.id} component={Link} to={page.path} size="small" aria-current={active ? "page" : undefined}
                sx={{
                  px: 1.5, py: 0.75,
                  color: active ? "#321941" : "#fff3fa",
                  bgcolor: active ? "#f5c5df" : "rgba(255,255,255,.09)",
                  "&:hover": { bgcolor: active ? "#ffd6e9" : "rgba(255,255,255,.18)" },
                }}>
                {page.name}
              </Button>
            );
          })}
        </Stack>
      </Container>
    </Box>
  );
}
