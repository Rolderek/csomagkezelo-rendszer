import { useEffect, useState } from "react";
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from "@mui/material";
import { Link } from "react-router";
import PageAccess from "../components/PageAccess";
import PackageFields from "../components/PackageFields";
import { packagePayload, packageValues } from "../utils/package";
import { getBlob, getData, putData } from "../api/apiCalls";
import { downloadBlob } from "../utils/download";
import { money } from "../utils/display";
import { statusLabels } from "../components/warehouse/warehouseHelpers";
import { useAuth } from "../provider/AuthContext";

function MyPackageList() {
  const [kind, setKind] = useState("sent");
  const [history, setHistory] = useState(false);
  const [packages, setPackages] = useState([]);
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [selected, setSelected] = useState(null);
  const [values, setValues] = useState({});
  const [errors, setErrors] = useState({});

  useEffect(() => {
    let cancelled = false;
    getData(`Package/mine/${kind}`, { history }).then((items) => {
      if (!cancelled) { setPackages(items); }
    }).catch((failure) => {
      if (!cancelled) { setPackages([]); setError(failure.message); }
    })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [kind, history, revision]);

  function reload() {
    setLoading(true);
    setError("");
    setRevision((current) => current + 1);
  }

  function edit(item) {
    setSelected(item);
    setValues(packageValues(item));
    setErrors({});
    setError("");
  }

  async function save(event) {
    event.preventDefault();
    if (busy) { return; }
    setBusy(true);
    setError("");
    try {
      await putData(`Package/${selected.id}`, packagePayload(values));
      setSelected(null);
      setSuccess("A csomag adatait módosítottuk. A díj és a helyfoglalás frissült.");
      reload();
    } catch (failure) {
      setError(failure.message);
      setErrors(failure.errors || {});
    } finally { setBusy(false); }
  }

  async function label(item) {
    setBusy(true);
    setError("");
    try { downloadBlob(await getBlob(`Package/${item.id}/label`), `csomag-${item.trackingNumber}.pdf`); }
    catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  return (
    <Stack spacing={2}>
      <Typography component="h1" variant="h5">Saját csomagok</Typography>
      <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
        <TextField select label="Csomagok" value={kind} sx={{ minWidth: 180 }} onChange={(event) => { setLoading(true); setKind(event.target.value); setError(""); }}>
          <MenuItem value="sent">Feladott</MenuItem><MenuItem value="received">Érkező</MenuItem>
        </TextField>
        <TextField select label="Időszak" value={history ? "history" : "current"} sx={{ minWidth: 180 }}
          onChange={(event) => { setLoading(true); setHistory(event.target.value === "history"); setError(""); }}>
          <MenuItem value="current">Aktuális csomagok</MenuItem><MenuItem value="history">Előzmények</MenuItem>
        </TextField>
        <Button onClick={reload} disabled={loading || busy}>Frissítés</Button>
      </Stack>
      {success && <Alert severity="success" onClose={() => setSuccess("")}>{success}</Alert>}
      {error && !selected && <Alert severity="error">{error}</Alert>}
      <Typography variant="body2">Saját feladást a tervezett felvétel előtti nap végéig és a futár elindulásáig módosíthatsz.</Typography>
      {loading ? <Typography>Betöltés…</Typography> : <TableContainer><Table size="small" sx={{ minWidth: 950 }} aria-label="Saját csomagok">
        <TableHead><TableRow>{["Azonosító", "Feladó / cím", "Címzett / cím", "Állapot", "Felvétel", "Díj", "Művelet"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
        <TableBody>{packages.map((item) => <TableRow key={item.id}>
          <TableCell><Link to={`/?trackingNumber=${encodeURIComponent(item.trackingNumber)}`}>{item.trackingNumber}</Link>{item.isArchived && <Typography variant="caption">Archivált</Typography>}</TableCell>
          <TableCell>{item.senderName}<br />{item.senderAddress}</TableCell><TableCell>{item.recipientName}<br />{item.recipientAddress}</TableCell>
          <TableCell>{statusLabels[item.currentStatus] || item.currentStatus}</TableCell><TableCell>{item.pickupDate?.slice(0, 10)}<br />{item.pickupSlot}</TableCell>
          <TableCell>{money(item.shippingCost)}<br />{item.isPaid ? "Fizetve" : "Kézbesítéskor fizetendő"}</TableCell>
          <TableCell><Stack spacing={1}>{item.canEdit && kind === "sent" && <Button disabled={busy} onClick={() => edit(item)}>Módosítás</Button>}
            <Button disabled={busy} onClick={() => label(item)}>PDF-címke</Button></Stack></TableCell>
        </TableRow>)}{!error && packages.length === 0 && <TableRow><TableCell colSpan={7}>Nincs ilyen csomag.</TableCell></TableRow>}</TableBody>
      </Table></TableContainer>}
      {selected && <Dialog open fullWidth maxWidth="md" onClose={() => { if (!busy) { setSelected(null); } }}>
        <Stack component="form" onSubmit={save}>
          <DialogTitle>Csomag módosítása</DialogTitle><DialogContent>
            <Stack spacing={2} sx={{ pt: 1 }}>{error && <Alert severity="error">{error}</Alert>}
              <Typography>{selected.trackingNumber}</Typography><PackageFields values={values} onChange={setValues} disabled={busy} errors={errors} /></Stack>
          </DialogContent><DialogActions><Button disabled={busy} onClick={() => setSelected(null)}>Mégse</Button><Button type="submit" variant="contained" disabled={busy}>Mentés</Button></DialogActions>
        </Stack>
      </Dialog>}
    </Stack>
  );
}

export default function MyPackages() {
  const { user } = useAuth();
  return <PageAccess><MyPackageList key={user.id} /></PageAccess>;
}
