import { useState } from "react";
import { Alert, Button, Stack, TextField, Typography } from "@mui/material";
import UserFields from "./UserFields";
import { useAuth } from "../provider/AuthContext";

export default function RegisterForm() {
  const { register } = useAuth();
  const [values, setValues] = useState({});
  const [password, setPassword] = useState("");
  const [confirmation, setConfirmation] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");

  async function submit(event) {
    event.preventDefault();
    if (busy) { return; }
    if (password !== confirmation) {
      setError("A két jelszó nem egyezik.");
      return;
    }
    setBusy(true);
    setError("");
    await register({ ...values, password });
    setBusy(false);
  }

  return (
    <Stack component="form" onSubmit={submit} spacing={2} sx={{ maxWidth: 850 }}>
      <Typography component="h1" variant="h5">Regisztráció</Typography>
      {error && <Alert severity="error">{error}</Alert>}
      <UserFields values={values} onChange={setValues} disabled={busy} phoneRequired />
      <TextField label="Jelszó (legalább 8 karakter)" type="password" autoComplete="new-password" required value={password}
        disabled={busy} onChange={(event) => setPassword(event.target.value)} slotProps={{ htmlInput: { minLength: 8 } }} />
      <TextField label="Jelszó újra" type="password" autoComplete="new-password" required value={confirmation}
        disabled={busy} onChange={(event) => setConfirmation(event.target.value)} />
      <Button type="submit" variant="contained" disabled={busy}>{busy ? "Mentés…" : "Regisztráció"}</Button>
    </Stack>
  );
}
