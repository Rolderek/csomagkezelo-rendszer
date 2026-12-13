import { useEffect, useState } from "react";
import { Alert, Button, Checkbox, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, MenuItem, Stack, Tab, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Tabs, TextField, Typography } from "@mui/material";
import { getData, putData } from "../api/apiCalls";
import PageAccess from "../components/PageAccess";
import { useAuth } from "../provider/AuthContext";
import { statusLabels } from "../components/warehouse/warehouseHelpers";
import { dateTime, money, resultLabels, taskLabels, userName } from "../utils/display";
import dayjs from "../utils/dayjs";

function CourierTasks({ courierId, historyOnly = false }) {
  const [tab, setTab] = useState(historyOnly ? 2 : 0);
  const [tasks, setTasks] = useState([]);
  const [revision, setRevision] = useState(0);
  const [period, setPeriod] = useState("day");
  const [date, setDate] = useState(dayjs().tz("Europe/Budapest").format("YYYY-MM-DD"));
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");
  const [selection, setSelection] = useState(null);
  const [reason, setReason] = useState("");
  const [paid, setPaid] = useState(false);

  useEffect(() => {
    let cancelled = false;
    const endpoint = tab === 2 ? `Package/${courierId}/history` : `Package/${courierId}/${tab === 0 ? "pickuptasks" : "deliverytasks"}`;
    getData(endpoint, tab === 2 ? { period, date } : {}).then((items) => { if (!cancelled) { setTasks(items); } })
      .catch((failure) => {
        if (!cancelled) { setTasks([]); setError(failure.message); }
      })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [courierId, tab, period, date, revision]);

  function reload() { setLoading(true); setError(""); setRevision((value) => value + 1); }

  function open(task, action, title) { setSelection({ task, action, title }); setReason(""); setPaid(false); setError(""); }

  async function perform(event) {
    event.preventDefault();
    if (busy) { return; }
    setBusy(true);
    setError("");
    try {
      const response = await putData(`Package/${selection.task.packageId}/${selection.action}`, {
        courierId: Number(courierId), reason: reason.trim(), isPaid: paid,
      });
      setSuccess(typeof response === "string" ? response : "A műveletet rögzítettük.");
      setSelection(null);
      reload();
    } catch (failure) { setError(failure.message); }
    finally { setBusy(false); }
  }

  function actionButtons(task) {
    const item = task.package;
    if (tab === 2) { return null; }
    if (task.taskType === "Pickup" && item.currentStatus === "AssignedForPickup") {
      return task.status === "Assigned"
        ? <Button disabled={busy} onClick={() => open(task, "startpickup", "Felvételi feladat megkezdése")}>Indulás felvételre</Button>
        : <><Button disabled={busy} onClick={() => open(task, "pickuppackage", "Csomag felvétele")}>Csomag felvéve</Button>
          <Button disabled={busy} onClick={() => open(task, "failpickup", "Sikertelen felvétel")}>Sikertelen felvétel</Button></>;
    }
    if (item.currentStatus === "AssignedForDelivery") {
      return <Button disabled={busy} onClick={() => open(task, "startdelivery", "Kiszállítás megkezdése")}>Indulás kiszállításra</Button>;
    }
    if (item.currentStatus === "OutForDelivery") {
      return <><Button disabled={busy} onClick={() => open(task, "completedelivery", "Kézbesítés és díj átvétele")}>Átvéve és kifizetve</Button>
        <Button disabled={busy} onClick={() => open(task, "faildelivery", "Sikertelen kézbesítés")}>Sikertelen kézbesítés</Button></>;
    }
    if (item.currentStatus === "FailedDelivery") {
      return <Button disabled={busy} onClick={() => open(task, "startreturn", "Visszaszállítás megkezdése")}>Visszaindulás a raktárba</Button>;
    }
    return <Typography variant="body2">Raktári bevételezésre vár.</Typography>;
  }

  return (
    <Stack spacing={2}>
      <Tabs value={tab} onChange={(_, value) => { setTab(value); setLoading(true); setError(""); }} variant="scrollable">
        <Tab label="Felvétel és beszállítás" disabled={historyOnly} /><Tab label="Kiszállítás és visszaút" disabled={historyOnly} /><Tab label="Előzmények" />
      </Tabs>
      <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
        {tab === 2 && <><TextField select label="Bontás" value={period} sx={{ minWidth: 150 }} onChange={(event) => { setPeriod(event.target.value); setLoading(true); setError(""); }}>
          <MenuItem value="day">Napi</MenuItem><MenuItem value="week">Heti (hétfő–vasárnap)</MenuItem><MenuItem value="month">Havi</MenuItem></TextField>
          <TextField label="Kiválasztott nap" type="date" value={date} required slotProps={{ inputLabel: { shrink: true } }} onChange={(event) => { if (event.target.value) { setDate(event.target.value); setLoading(true); setError(""); } }} /></>}
        <Button disabled={loading || busy} onClick={reload}>Frissítés</Button>
      </Stack>
      {success && <Alert severity="success" onClose={() => setSuccess("")}>{success}</Alert>}
      {error && !selection && <Alert severity="error">{error}</Alert>}
      {tab === 2 && <Typography variant="body2">Az ismeretlen befejezési idejű régi feladatok minden időszakban láthatók, külön jelöléssel.</Typography>}
      {loading ? <Typography>Betöltés…</Typography> : <TableContainer><Table size="small" sx={{ minWidth: 1150 }} aria-label="Futár feladatai">
        <TableHead><TableRow>{["Csomag", "Feladó", "Címzett", "Méret / díj", "Állapot", "Feladat", "Időpontok / eredmény", "Művelet"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
        <TableBody>{tasks.map((task) => <TableRow key={task.id}>
          <TableCell>{task.package.trackingNumber}</TableCell><TableCell>{task.package.senderName}<br />{task.package.senderAddress}<br />{task.package.senderPhoneNumber}</TableCell>
          <TableCell>{task.package.recipientName}<br />{task.package.recipientAddress}<br />{task.package.recipientPhoneNumber}</TableCell>
          <TableCell>{task.package.size}<br />{money(task.package.shippingCost)}</TableCell><TableCell>{statusLabels[task.package.currentStatus] || task.package.currentStatus}</TableCell>
          <TableCell>{task.taskType === "Pickup" ? "Felvétel" : "Kiszállítás"}<br />{taskLabels[task.status]}{task.isLocked && <Typography variant="caption">Zárolva</Typography>}</TableCell>
          <TableCell>Indulás: {dateTime(task.startedAt)}<br />Befejezés: {task.completedAt ? dateTime(task.completedAt) : task.status === "Completed" ? "Ismeretlen" : "Még folyamatban"}<br />
            {resultLabels[task.result] || ""}<br />{task.failureReason || ""}</TableCell>
          <TableCell><Stack spacing={1}>{actionButtons(task)}</Stack></TableCell>
        </TableRow>)}{!error && tasks.length === 0 && <TableRow><TableCell colSpan={8}>Nincs ilyen feladat.</TableCell></TableRow>}</TableBody>
      </Table></TableContainer>}
      {selection && <Dialog open fullWidth maxWidth="sm" onClose={() => { if (!busy) { setSelection(null); } }}><Stack component="form" onSubmit={perform}>
        <DialogTitle>{selection.title}</DialogTitle><DialogContent><Stack spacing={2} sx={{ pt: 1 }}>
          <Typography>{selection.task.package.trackingNumber}</Typography>{error && <Alert severity="error">{error}</Alert>}
          {selection.action.startsWith("fail") && <TextField label="Indoklás" required multiline rows={3} value={reason} disabled={busy}
            onChange={(event) => setReason(event.target.value)} slotProps={{ htmlInput: { maxLength: 300 } }} />}
          {selection.action === "completedelivery" && <><Typography>Átveendő szállítási díj: {money(selection.task.package.shippingCost)}</Typography>
            <FormControlLabel label="A címzett átvette a csomagot, a szállítási díjat átvettem." control={<Checkbox checked={paid} onChange={(event) => setPaid(event.target.checked)} disabled={busy} />} /></>}
        </Stack></DialogContent><DialogActions><Button onClick={() => setSelection(null)} disabled={busy}>Mégse</Button>
          <Button type="submit" variant="contained" disabled={busy || (selection.action === "completedelivery" && !paid)}>Rögzítés</Button></DialogActions>
      </Stack></Dialog>}
    </Stack>
  );
}

export default function Courier() {
  const { user, isAdmin } = useAuth();
  const [couriers, setCouriers] = useState([]);
  const [selectedCourierId, setSelectedCourierId] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    if (!isAdmin) { return; }
    let cancelled = false;
    getData("User").then((users) => {
      if (!cancelled) { setCouriers(users.filter((item) => item.role === "Courier")); }
    }).catch((failure) => { if (!cancelled) { setError(failure.message); } })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [isAdmin]);

  const selectedCourier = couriers.find((item) => item.id === Number(selectedCourierId));
  const courierId = isAdmin ? selectedCourier?.id : user.id;
  const historyOnly = isAdmin && selectedCourier?.isActive === false;

  return <PageAccess roles={["Courier", "Admin"]}>
    <Stack spacing={2}>
      <Typography component="h1" variant="h5">Futárfeladatok</Typography>
      {isAdmin && <>
        {error && <Alert severity="error">{error}</Alert>}
        <TextField select label="Futár" value={selectedCourierId} disabled={loading} onChange={(event) => setSelectedCourierId(event.target.value)} sx={{ maxWidth: 500 }}>
          <MenuItem value="">Válassz futárt</MenuItem>
          {couriers.map((courier) => <MenuItem key={courier.id} value={courier.id}>
            {userName(courier)}{!courier.isActive && " (inaktív)"}
          </MenuItem>)}
        </TextField>
        {!loading && !error && couriers.length === 0 && <Alert severity="info">Nincs választható futár.</Alert>}
        {historyOnly && <Alert severity="info">Inaktív futárnál csak az előzmények tekinthetők meg.</Alert>}
      </>}
      {courierId && <CourierTasks key={courierId} courierId={courierId} historyOnly={historyOnly} />}
    </Stack>
  </PageAccess>;
}
