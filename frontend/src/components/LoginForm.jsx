import { useState } from "react";
import { Button, Stack, TextField, Typography } from "@mui/material";
import { Link } from "react-router";
import { useAuth } from "../provider/AuthContext";

export default function LoginForm() {
  const { logIn } = useAuth();
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");
  const [busy, setBusy] = useState(false);

  async function submit(event) {
    event.preventDefault();
    if (busy) { return; }
    setBusy(true);
    await logIn(username.trim(), password);
    setBusy(false);
  }

  return (
    <Stack component="form" onSubmit={submit} spacing={2}>
      <Typography component="h2" variant="h6">Bejelentkezés</Typography>
      <TextField label="Felhasználónév" value={username} onChange={(event) => setUsername(event.target.value)} required autoComplete="username" disabled={busy} />
      <TextField label="Jelszó" value={password} onChange={(event) => setPassword(event.target.value)} required type="password" autoComplete="current-password" disabled={busy} />
      <Button type="submit" variant="contained" disabled={busy}>{busy ? "Belépés…" : "Bejelentkezés"}</Button>
      <Link to="/register">Új fiók regisztrálása</Link>
    </Stack>
  );
}
