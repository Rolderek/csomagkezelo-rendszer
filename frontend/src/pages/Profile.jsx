import { useEffect, useState } from "react";
import { Alert, Button, Stack, Typography } from "@mui/material";
import PageAccess from "../components/PageAccess";
import UserFields from "../components/UserFields";
import { deleteData, getData } from "../api/apiCalls";
import { useAuth } from "../provider/AuthContext";
import { roleLabels } from "../utils/display";

function ProfileForm() {
  const { user, logOut, setAlert, updateUser } = useAuth();
  const [profile, setProfile] = useState(null);
  const [error, setError] = useState("");
  const [errors, setErrors] = useState({});
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    let cancelled = false;
    getData(`User/${user.id}`).then((data) => { if (!cancelled) { setProfile(data); } })
      .catch((failure) => { if (!cancelled) { setError(failure.message); } });
    return () => { cancelled = true; };
  }, [user.id]);

  async function save(event) {
    event.preventDefault();
    setBusy(true);
    setError("");
    setErrors({});
    try {
      const { userName, firstName, lastName, email, address, phoneNumber } = profile;
      await updateUser({ userName, firstName, lastName, email, address, phoneNumber });
    } catch (failure) { setError(failure.message); setErrors(failure.errors || {}); }
    finally { setBusy(false); }
  }

  async function archive() {
    if (!window.confirm("Archiválod a saját fiókodat? A folyamatban lévő ügyfélcsomagokat tovább szállítják. Aktív futárfeladat esetén előbb adminisztrátori átadás szükséges.")) { return; }
    setBusy(true);
    setError("");
    try {
      await deleteData("User/me");
      logOut();
      setAlert({ message: "A fiókot archiváltuk.", severity: "success" });
    } catch (failure) { setError(failure.message); setBusy(false); }
  }

  return (
    <Stack spacing={2} sx={{ maxWidth: 900 }}>
      <Typography component="h1" variant="h5">Saját profil</Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {!profile ? <Typography>Profil betöltése…</Typography> : <>
        <Typography>Szerepkör: {roleLabels[profile.role] || profile.role}</Typography>
        <Stack component="form" onSubmit={save} spacing={2}>
          <UserFields values={profile} onChange={setProfile} disabled={busy} errors={errors} />
          <Button type="submit" variant="contained" disabled={busy}>Adatok mentése</Button>
        </Stack>
        <Button color="error" variant="outlined" disabled={busy} onClick={archive}>Fiók archiválása</Button>
      </>}
    </Stack>
  );
}

export default function Profile() {
  const { user } = useAuth();
  return <PageAccess><ProfileForm key={user.id} /></PageAccess>;
}
