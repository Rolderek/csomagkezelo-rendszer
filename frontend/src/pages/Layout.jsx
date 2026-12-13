import { Outlet } from "react-router";
import { Alert, Box, Container } from "@mui/material";
import Nav from "../components/Nav";
import { useAuth } from "../provider/AuthContext";

export default function Layout() {
  const { alert, setAlert } = useAuth();
  return (
    <>
      <Nav />
      <Container component="main" maxWidth="xl" sx={{ py: 3 }}>
        {alert && <Alert severity={alert.severity} onClose={() => setAlert(null)} sx={{ mb: 2 }}>{alert.message}</Alert>}
        <Box><Outlet /></Box>
      </Container>
    </>
  );
}
