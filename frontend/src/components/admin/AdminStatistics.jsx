import { useEffect, useState } from "react";
import { Alert, Button, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, TextField, Typography } from "@mui/material";
import { getData } from "../../api/apiCalls";
import { dateTime } from "../../utils/display";

function number(value) { return value == null ? "Ismeretlen" : Number(value).toLocaleString("hu-HU", { maximumFractionDigits: 2 }); }

export default function AdminStatistics() {
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [query, setQuery] = useState({});
  const [warehouse, setWarehouse] = useState(null);
  const [couriers, setCouriers] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let cancelled = false;
    Promise.all([getData("Statistics/warehouse", query), getData("Statistics/couriers", query)]).then(([stock, rows]) => {
      if (!cancelled) { setWarehouse(stock); setCouriers(rows); }
    }).catch((failure) => {
      if (!cancelled) { setWarehouse(null); setCouriers([]); setError(failure.message); }
    })
      .finally(() => { if (!cancelled) { setLoading(false); } });
    return () => { cancelled = true; };
  }, [query]);

  function submit(event) {
    event.preventDefault();
    setLoading(true);
    setError("");
    setQuery({ ...(from ? { from } : {}), ...(to ? { to } : {}) });
  }

  return (
    <Stack spacing={2}>
      <Stack component="form" onSubmit={submit} direction={{ xs: "column", sm: "row" }} spacing={1}>
        <TextField type="date" label="Kezdőnap" value={from} onChange={(event) => setFrom(event.target.value)} slotProps={{ inputLabel: { shrink: true } }} />
        <TextField type="date" label="Zárónap" value={to} onChange={(event) => setTo(event.target.value)} slotProps={{ inputLabel: { shrink: true }, htmlInput: { min: from || undefined } }} />
        <Button type="submit" disabled={loading} variant="outlined">Lekérdezés</Button>
      </Stack>
      {error && <Alert severity="error">{error}</Alert>}
      {loading ? <Typography>Betöltés…</Typography> : !error && <>
        <Typography component="h2" variant="h6">Raktár aktuális kihasználtsága</Typography>
        {warehouse && <Typography>{number(warehouse.packageCount)} csomag. Foglalt kapacitás: {number(warehouse.usedCapacity)} / {number(warehouse.capacity)} helyegység ({number(warehouse.utilizationPercent)}%).</Typography>}
        <Typography component="h2" variant="h6">Raktári előzmények</Typography>
        <TableContainer><Table size="small" aria-label="Raktári statisztika">
          <TableHead><TableRow>{["Időpont", "Csomagszám", "Foglalt kapacitás", "Teljes kapacitás", "Kihasználtság"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
          <TableBody>{(warehouse?.history || []).map((item) => <TableRow key={item.id}>
            <TableCell>{dateTime(item.date)}</TableCell><TableCell>{number(item.packageCount)}</TableCell><TableCell>{number(item.usedCapacity)}</TableCell>
            <TableCell>{number(item.capacity)}</TableCell><TableCell>{number(item.utilizationPercent)}%</TableCell>
          </TableRow>)}{!warehouse?.history?.length && <TableRow><TableCell colSpan={5}>Nincs raktári naplóadat a kiválasztott időszakban.</TableCell></TableRow>}</TableBody>
        </Table></TableContainer>
        <Typography component="h2" variant="h6">Futárok napi teljesítménye</Typography>
        <Typography variant="body2">Az átlagos idő az első tényleges csomagfelvételtől a sikeres kézbesítésig tart. A hiányzó régi időadatot ismeretlenként jelöljük.</Typography>
        <TableContainer><Table size="small" aria-label="Futárok statisztikája">
          <TableHead><TableRow>{["Futár", "Nap", "Kézbesített csomag", "Átlagos idő (óra)"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
          <TableBody>{couriers.map((item) => <TableRow key={`${item.courierId}-${item.date}`}>
            <TableCell>{item.courierName} (#{item.courierId})</TableCell><TableCell>{item.date?.slice(0, 10)}</TableCell>
            <TableCell>{item.deliveredCount}</TableCell><TableCell>{number(item.averageDeliveryHours)}</TableCell>
          </TableRow>)}{couriers.length === 0 && <TableRow><TableCell colSpan={4}>Nincs sikeres kézbesítés a kiválasztott időszakban.</TableCell></TableRow>}</TableBody>
        </Table></TableContainer>
      </>}
    </Stack>
  );
}
