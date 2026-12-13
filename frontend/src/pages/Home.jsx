import { Box, Paper, Stack, Typography } from "@mui/material";
import LoginForm from "../components/LoginForm";
import TrackPackageForm from "../components/TrackPackageForm";
import { useAuth } from "../provider/AuthContext";

const panelStyle = { p: { xs: 2, sm: 3 }, minWidth: 0 };

export default function Home() {
  const { isAuthenticated } = useAuth();
  return (
    <Stack spacing={3}>
      <Box sx={{
        px: { xs: 2.5, sm: 4 }, py: { xs: 3, sm: 4.5 }, borderRadius: 2,
        color: "#fff3fa", bgcolor: "#512454",
        backgroundImage: "radial-gradient(ellipse at 100% 0, rgba(255,188,119,.24), transparent 58%), linear-gradient(110deg, #45204f, #822b60)",
      }}>
        <Typography component="h1" variant="h4" sx={{ mb: 1 }}>Csomagkezelés</Typography>
        <Typography sx={{ maxWidth: 650 }}>Csomagot regisztráció nélkül is feladhatsz. A csomag útját az azonosítóval követheted.</Typography>
      </Box>
      <Box sx={{
        display: "grid", gap: 2.5, alignItems: "start",
        gridTemplateColumns: { xs: "minmax(0, 1fr)", md: isAuthenticated ? "minmax(0, 1fr)" : "minmax(0, 5fr) minmax(0, 3fr)" },
      }}>
        <Paper component="section" variant="outlined" sx={panelStyle}>
          <Typography component="h2" variant="h6" sx={{ mb: 2 }}>Nyilvános csomagkövetés</Typography>
          <TrackPackageForm />
        </Paper>
        {!isAuthenticated && <Paper component="section" variant="outlined" id="belepes" sx={panelStyle}><LoginForm /></Paper>}
      </Box>
    </Stack>
  );
}
