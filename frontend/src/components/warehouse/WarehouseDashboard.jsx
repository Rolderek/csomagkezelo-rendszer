import { useEffect, useRef, useState } from "react";
import { Alert, Button, Stack, Tab, Tabs, TextField, Typography } from "@mui/material";
import { assignCourier, assignDeliveries, getWarehouseData, receivePackage } from "../../api/warehouseApi";
import CourierAssignmentDialog from "./CourierAssignmentDialog";
import WarehouseConfirmDialog from "./WarehouseConfirmDialog";
import WarehousePackageTable from "./WarehousePackageTable";
import AssignmentResult from "./AssignmentResult";
import { getPackageSpace } from "./warehouseHelpers";

const tabs = ["Raktári készlet", "Felvételi igények", "Futároknál", "Kiszállításra vár"];

export default function WarehouseDashboard() {
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [revision, setRevision] = useState(0);
  const [tab, setTab] = useState(0);
  const [search, setSearch] = useState("");
  const [selection, setSelection] = useState(null);
  const [busy, setBusy] = useState(false);
  const [actionError, setActionError] = useState("");
  const [success, setSuccess] = useState("");
  const [assignmentResult, setAssignmentResult] = useState(null);
  const saving = useRef(false);

  useEffect(() => {
    let cancelled = false;
    getWarehouseData().then((value) => { if (!cancelled) { setData(value); } })
      .catch((failure) => { if (!cancelled) { setError(failure.message); setData(null); } })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [revision]);

  function refresh() {
    setLoading(true);
    setError("");
    setRevision((value) => value + 1);
  }

  function openAction(item, kind) {
    setActionError("");
    setSuccess("");
    setSelection({ package: item, kind });
  }

  async function perform(action, message) {
    if (saving.current) { return; }
    saving.current = true;
    setBusy(true);
    setActionError("");
    try {
      const result = await action();
      if (selection.kind === "auto") { setAssignmentResult(result); }
      setSuccess(message);
      setSelection(null);
      refresh();
    } catch (failure) {
      setActionError(failure.message);
      if (failure.status === 409 || failure.status === 404) { refresh(); }
    } finally {
      saving.current = false;
      setBusy(false);
    }
  }

  function saveCourier(courierId) {
    return perform(() => assignCourier(selection.package.id, courierId, selection.kind), "A futárkiosztást rögzítettük.");
  }

  function confirmAction() {
    if (selection.kind === "auto") { return perform(assignDeliveries, "Az automatikus kiosztás befejeződött."); }
    return perform(() => receivePackage(selection.package.id, selection.package.courierId), "A csomagot bevételeztük.");
  }

  const warehouse = data?.warehouse || [];
  const pickups = data?.pickups || [];
  const waiting = data?.waiting || [];
  const assigned = data?.assigned || [];
  const couriers = data?.couriers || [];
  const lists = [warehouse, [...pickups, ...assigned.filter((item) => item.currentStatus === "AssignedForPickup")],
    assigned.filter((item) => !["AssignedForPickup", "AssignedForDelivery"].includes(item.currentStatus)), waiting];
  const query = search.trim().toLocaleLowerCase("hu-HU");
  const filtered = lists[tab].filter((item) => [item.trackingNumber, item.senderName, item.senderAddress, item.recipientName, item.recipientAddress]
    .some((value) => (value || "").toLocaleLowerCase("hu-HU").includes(query)));
  const space = warehouse.every((item) => getPackageSpace(item.size) > 0)
    ? warehouse.reduce((sum, item) => sum + getPackageSpace(item.size), 0) : null;

  return (
    <Stack spacing={2}>
      <Typography component="h1" variant="h5">Raktárkezelés</Typography>
      {error && <Alert severity="error">{error}</Alert>}
      {success && <Alert severity="success" onClose={() => setSuccess("")}>{success}</Alert>}
      {actionError && !selection && <Alert severity="error">{actionError}</Alert>}
      {data && <Typography>Raktárban: {warehouse.length} csomag, {space ?? "ismeretlen"} helyegység. Kiosztatlan felvétel: {pickups.length}. Kiszállításra vár: {waiting.length}.</Typography>}
      <Stack direction={{ xs: "column", sm: "row" }} spacing={1}>
        <TextField label="Keresés név, cím vagy azonosító szerint" value={search} onChange={(event) => setSearch(event.target.value)} sx={{ minWidth: 280 }} />
        <Button disabled={loading || busy} onClick={refresh}>Frissítés</Button>
        <Button variant="outlined" disabled={loading || busy || waiting.length === 0} onClick={() => openAction(null, "auto")}>Automatikus kiszállítási kiosztás</Button>
      </Stack>
      <Tabs value={tab} onChange={(_, value) => setTab(value)} variant="scrollable" aria-label="Raktári listák">
        {tabs.map((label, index) => <Tab key={label} label={`${label} (${lists[index].length})`} />)}
      </Tabs>
      <Typography variant="body2">A kiosztott kiszállítás a futár indulásáig a raktári készlet része. Megkezdett feladatot adminisztrátor adhat át.</Typography>
      {assignmentResult && <AssignmentResult result={assignmentResult} couriers={couriers} onClose={() => setAssignmentResult(null)} />}
      {loading ? <Typography>Betöltés…</Typography> : data && <WarehousePackageTable packages={filtered} couriers={couriers}
        waitingIds={new Set(waiting.map((item) => item.id))} disabled={busy} onAction={openAction} />}
      {selection && ["pickup", "delivery", "reassign"].includes(selection.kind) && <CourierAssignmentDialog selection={selection} couriers={couriers}
        busy={busy} error={actionError} onClose={() => setSelection(null)} onConfirm={saveCourier} />}
      {selection && ["receive", "auto"].includes(selection.kind) && <WarehouseConfirmDialog selection={selection} couriers={couriers}
        waitingCount={waiting.length} busy={busy} error={actionError} onClose={() => setSelection(null)} onConfirm={confirmAction} />}
    </Stack>
  );
}
