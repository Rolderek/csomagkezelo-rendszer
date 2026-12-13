import { useEffect, useState } from "react";
import { Alert, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, MenuItem, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from "@mui/material";
import { deleteData, getBlob, getData, putData } from "../../api/apiCalls";
import PackageFields from "../PackageFields";
import { packagePayload, packageValues } from "../../utils/package";
import CourierAssignmentDialog from "../warehouse/CourierAssignmentDialog";
import { statusLabels } from "../warehouse/warehouseHelpers";
import { dateTime, money, userName } from "../../utils/display";
import { downloadBlob } from "../../utils/download";

export default function AdminPackages() {
  const [packages, setPackages] = useState([]);
  const [users, setUsers] = useState([]);
  const [includeArchived, setIncludeArchived] = useState(false);
  const [search, setSearch] = useState("");
  const [revision, setRevision] = useState(0);
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [errors, setErrors] = useState({});
  const [success, setSuccess] = useState("");
  const [editing, setEditing] = useState(null);
  const [values, setValues] = useState({});
  const [assigning, setAssigning] = useState(null);
  const [audit, setAudit] = useState(null);

  useEffect(() => {
    let cancelled = false;
    Promise.all([getData("AdminPackage", { includeArchived }), getData("User")]).then(([items, accounts]) => {
      if (!cancelled) { setPackages(items); setUsers(accounts); }
    }).catch((failure) => { if (!cancelled) { setError(failure.message); } })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [includeArchived, revision]);

  function reload() { setLoading(true); setError(""); setRevision((value) => value + 1); }

  function edit(item) {
    setEditing(item);
    setValues({ ...packageValues(item), senderId: item.senderId ?? "", recipientId: item.recipientId ?? "" });
    setError("");
    setErrors({});
  }

  async function save(event) {
    event.preventDefault();
    if (busy) { return; }
    setBusy(true);
    setError("");
    try {
      await putData(`AdminPackage/${editing.id}`, { ...packagePayload(values),
        senderId: values.senderId === "" ? null : Number(values.senderId),
        recipientId: values.recipientId === "" ? null : Number(values.recipientId) });
      setEditing(null);
      setSuccess("A személyes és szállítási adatokat mentettük. A fizetett díj megmarad; a nem fizetett díj méretváltozáskor frissül.");
      reload();
    } catch (failure) { setError(failure.message); setErrors(failure.errors || {}); }
    finally { setBusy(false); }
  }

  async function assign(courierId) {
    setBusy(true);
    setError("");
    try {
      await putData(`AdminPackage/${assigning.package.id}/courier`, { courierId });
      setAssigning(null);
      setSuccess("A feladatot átadtuk a kijelölt futárnak. A csomag állapota megmaradt.");
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  async function archive(item) {
    if (!window.confirm(`Archiválod a kézbesített csomagot: ${item.trackingNumber}?`)) { return; }
    setBusy(true);
    setError("");
    try {
      await deleteData(`AdminPackage/${item.id}`);
      setSuccess("A csomagot archiváltuk. A saját előzmények és a nyilvános követés megmaradnak.");
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  async function history(item) {
    setBusy(true);
    setError("");
    try { setAudit({ package: item, items: await getData(`AdminPackage/${item.id}/history`) }); }
    catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  async function label(item) {
    setBusy(true);
    setError("");
    try { downloadBlob(await getBlob(`Package/${item.id}/label`), `csomag-${item.trackingNumber}.pdf`); }
    catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  const query = search.trim().toLocaleLowerCase("hu-HU");
  const filtered = packages.filter((item) => [item.trackingNumber, item.senderName, item.recipientName, item.senderAddress, item.recipientAddress]
    .some((value) => (value || "").toLocaleLowerCase("hu-HU").includes(query)));
  const couriers = users.filter((item) => item.role === "Courier" && item.isActive);

  return (
    <Stack spacing={2}>
      <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
        <TextField label="Csomag, név vagy cím keresése" value={search} onChange={(event) => setSearch(event.target.value)} />
        <FormControlLabel label="Archivált csomagok is" control={<Checkbox checked={includeArchived} onChange={(event) => { setIncludeArchived(event.target.checked); setLoading(true); setError(""); }} />} />
        <Button onClick={reload} disabled={loading || busy}>Frissítés</Button>
      </Stack>
      {error && !editing && !assigning && <Alert severity="error">{error}</Alert>}
      {success && <Alert severity="success" onClose={() => setSuccess("")}>{success}</Alert>}
      <Typography variant="body2">Az adatjavítás és a futárváltás külön művelet. Kézbesítetlen csomag nem archiválható. Megkezdett feladat is átadható másik aktív futárnak, ha van szabad autókapacitása.</Typography>
      {loading ? <Typography>Betöltés…</Typography> : <TableContainer><Table size="small" sx={{ minWidth: 1200 }} aria-label="Összes csomag">
        <TableHead><TableRow>{["Csomag", "Feladó", "Címzett", "Felvétel", "Méret / tömeg", "Díj", "Állapot", "Futár", "Művelet"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
        <TableBody>{filtered.map((item) => <TableRow key={item.id}>
          <TableCell>#{item.id}<br />{item.trackingNumber}<br />{item.isArchived ? "Archivált" : "Aktív"}</TableCell>
          <TableCell>{item.senderName}<br />{item.senderAddress}<br />{item.senderPhoneNumber}</TableCell>
          <TableCell>{item.recipientName}<br />{item.recipientAddress}<br />{item.recipientPhoneNumber}<br />{item.recipientEmail}</TableCell>
          <TableCell>{item.pickupDate?.slice(0, 10)}<br />{item.pickupSlot}</TableCell><TableCell>{item.size}<br />{item.weight} g</TableCell>
          <TableCell>{money(item.shippingCost)}<br />{item.isPaid ? "Fizetve" : "Fizetendő"}</TableCell><TableCell>{statusLabels[item.currentStatus] || item.currentStatus}</TableCell>
          <TableCell>{item.courierId ? userName(users.find((account) => account.id === item.courierId) || { id: item.courierId }) : "Nincs kiosztva"}</TableCell>
          <TableCell><Stack spacing={1}>{!item.isArchived && <>
            <Button disabled={busy} onClick={() => edit(item)}>Adatjavítás</Button>
            {item.courierId && item.currentStatus !== "Delivered" && <Button disabled={busy} onClick={() => { setAssigning({ package: item, kind: "reassign" }); setError(""); }}>Feladat átadása</Button>}
            {item.currentStatus === "Delivered" && <Button disabled={busy} color="error" onClick={() => archive(item)}>Archiválás</Button>}
          </>}<Button disabled={busy} onClick={() => history(item)}>Eseménynapló</Button><Button disabled={busy} onClick={() => label(item)}>PDF-címke</Button></Stack></TableCell>
        </TableRow>)}{filtered.length === 0 && <TableRow><TableCell colSpan={9}>Nincs találat.</TableCell></TableRow>}</TableBody>
      </Table></TableContainer>}
      {editing && <Dialog open fullWidth maxWidth="md" onClose={() => { if (!busy) { setEditing(null); } }}><Stack component="form" onSubmit={save}>
        <DialogTitle>Csomag adatainak javítása – #{editing.id}</DialogTitle><DialogContent><Stack spacing={2} sx={{ pt: 1 }}>
          {error && <Alert severity="error">{error}</Alert>}<PackageFields values={values} onChange={setValues} disabled={busy} errors={errors} />
          {[["senderId", "Feladó fiókja"], ["recipientId", "Címzett fiókja"]].map(([name, title]) => <TextField key={name} select label={title} value={values[name]} disabled={busy}
            onChange={(event) => setValues({ ...values, [name]: event.target.value })}>
            <MenuItem value="">Vendég, nincs fiókhoz kapcsolva</MenuItem>{users.filter((account) => account.isActive || account.id === Number(values[name])).map((account) =>
              <MenuItem key={account.id} value={account.id}>{userName(account)} – {account.email}{!account.isActive && " (archivált)"}</MenuItem>)}
          </TextField>)}
          <Typography>Fizetési állapot: {editing.isPaid ? "fizetve" : "fizetendő"}. Rögzített díj: {money(editing.shippingCost)}.</Typography>
        </Stack></DialogContent><DialogActions><Button disabled={busy} onClick={() => setEditing(null)}>Mégse</Button><Button disabled={busy} type="submit" variant="contained">Mentés</Button></DialogActions>
      </Stack></Dialog>}
      {assigning && <CourierAssignmentDialog selection={assigning} couriers={couriers} busy={busy} error={error} onClose={() => setAssigning(null)} onConfirm={assign} />}
      {audit && <Dialog open fullWidth maxWidth="lg" onClose={() => setAudit(null)}><DialogTitle>Eseménynapló – {audit.package.trackingNumber}</DialogTitle><DialogContent>
        <TableContainer><Table size="small" sx={{ minWidth: 900 }} aria-label="Csomag adminisztrátori eseménynaplója">
          <TableHead><TableRow>{["Időpont", "Állapot", "Leírás", "Módosító", "Futár"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
          <TableBody>{audit.items.map((item, index) => <TableRow key={item.id || index}>
            <TableCell>{dateTime(item.changedAt)}</TableCell><TableCell>{statusLabels[item.status] || item.status}</TableCell><TableCell>{item.description || "—"}</TableCell>
            <TableCell>{item.changedByUserName || "Ismeretlen / vendég"}{item.changedByUserId && ` (#${item.changedByUserId})`}</TableCell>
            <TableCell>{item.courierName || "—"}{item.courierId && ` (#${item.courierId})`}</TableCell>
          </TableRow>)}</TableBody>
        </Table></TableContainer>
      </DialogContent><DialogActions><Button onClick={() => setAudit(null)}>Bezárás</Button></DialogActions></Dialog>}
    </Stack>
  );
}
