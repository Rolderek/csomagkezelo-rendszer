import { useEffect, useState } from "react";
import { Alert, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, MenuItem, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField } from "@mui/material";
import { deleteData, getData, putData } from "../../api/apiCalls";
import UserFields from "../UserFields";
import { useAuth } from "../../provider/AuthContext";
import { roleLabels, userName } from "../../utils/display";

export default function AdminUsers() {
  const { user, logOut, setAlert } = useAuth();
  const [users, setUsers] = useState([]);
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [search, setSearch] = useState("");
  const [inactive, setInactive] = useState(false);
  const [selected, setSelected] = useState(null);
  const [errors, setErrors] = useState({});

  useEffect(() => {
    let cancelled = false;
    getData("User").then((data) => { if (!cancelled) { setUsers(data); } })
      .catch((failure) => { if (!cancelled) { setError(failure.message); } })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [revision]);

  function reload() { setLoading(true); setError(""); setRevision((value) => value + 1); }

  async function save(event) {
    event.preventDefault();
    setBusy(true);
    setError("");
    try {
      await putData(`User/update/${selected.id}`, selected);
      if (Number(user.id) === selected.id && (selected.role !== user.role || !selected.isActive)) {
        logOut();
        setAlert({ message: "A saját jogosultságod módosult. Aktív fiókkal jelentkezz be újra.", severity: "info" });
        return;
      }
      setSelected(null);
      setSuccess("A felhasználó adatait mentettük.");
      reload();
    } catch (failure) { setError(failure.message); setErrors(failure.errors || {}); }
    finally { setBusy(false); }
  }

  async function archive(item) {
    if (!window.confirm(`Archiválod ezt a fiókot: ${userName(item)}? Aktív futárfeladatait előbb add át másik futárnak.`)) { return; }
    setBusy(true);
    setError("");
    try {
      await deleteData(`User/${item.id}`);
      if (Number(user.id) === item.id) { logOut(); return; }
      setSuccess("A fiókot archiváltuk. Az ügyfél csomagjai tovább szállíthatók.");
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  const query = search.trim().toLocaleLowerCase("hu-HU");
  const filtered = users.filter((item) => (inactive || item.isActive) &&
    [item.userName, item.firstName, item.lastName, item.email].some((value) => (value || "").toLocaleLowerCase("hu-HU").includes(query)));

  return (
    <Stack spacing={2}>
      <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
        <TextField label="Név vagy e-mail keresése" value={search} onChange={(event) => setSearch(event.target.value)} />
        <FormControlLabel label="Archivált fiókok is" control={<Checkbox checked={inactive} onChange={(event) => setInactive(event.target.checked)} />} />
        <Button disabled={loading || busy} onClick={reload}>Frissítés</Button>
      </Stack>
      {error && !selected && <Alert severity="error">{error}</Alert>}{success && <Alert severity="success" onClose={() => setSuccess("")}>{success}</Alert>}
      {loading ? "Betöltés…" : <TableContainer><Table size="small" sx={{ minWidth: 900 }} aria-label="Felhasználók">
        <TableHead><TableRow>{["Azonosító / fiók", "Név", "E-mail / telefon", "Cím", "Szerepkör", "Állapot", "Művelet"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
        <TableBody>{filtered.map((item) => <TableRow key={item.id}>
          <TableCell>#{item.id}<br />{item.userName}</TableCell><TableCell>{userName(item)}</TableCell>
          <TableCell>{item.email}<br />{item.phoneNumber}</TableCell><TableCell>{item.address}</TableCell>
          <TableCell>{roleLabels[item.role] || item.role}</TableCell><TableCell>{item.isActive ? "Aktív" : "Archivált"}</TableCell>
          <TableCell><Button disabled={busy} onClick={() => { setSelected({ ...item }); setError(""); setErrors({}); }}>Módosítás</Button>
            {item.isActive && <Button disabled={busy} color="error" onClick={() => archive(item)}>Archiválás</Button>}</TableCell>
        </TableRow>)}{filtered.length === 0 && <TableRow><TableCell colSpan={7}>Nincs találat.</TableCell></TableRow>}</TableBody>
      </Table></TableContainer>}
      {selected && <Dialog open fullWidth maxWidth="md" onClose={() => { if (!busy) { setSelected(null); } }}><Stack component="form" onSubmit={save}>
        <DialogTitle>Felhasználó módosítása – #{selected.id}</DialogTitle><DialogContent><Stack spacing={2} sx={{ pt: 1 }}>
          {error && <Alert severity="error">{error}</Alert>}<UserFields values={selected} onChange={setSelected} disabled={busy} errors={errors} />
          <TextField select label="Szerepkör" value={selected.role} disabled={busy} onChange={(event) => setSelected({ ...selected, role: event.target.value })}>
            {Object.entries(roleLabels).map(([value, label]) => <MenuItem key={value} value={value}>{label}</MenuItem>)}
          </TextField><FormControlLabel label="Aktív fiók" control={<Checkbox checked={!!selected.isActive} disabled={busy} onChange={(event) => setSelected({ ...selected, isActive: event.target.checked })} />} />
        </Stack></DialogContent><DialogActions><Button disabled={busy} onClick={() => setSelected(null)}>Mégse</Button><Button disabled={busy} type="submit" variant="contained">Mentés</Button></DialogActions>
      </Stack></Dialog>}
    </Stack>
  );
}
