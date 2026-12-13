import { Alert, Button, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import { getCourierName } from "./warehouseHelpers";

export default function AssignmentResult({ result, couriers, onClose }) {
  return <Stack spacing={1}>
    <Typography component="h2" variant="h6">Kiosztás eredménye</Typography>
    <Alert severity="info">Kiosztva: {result.assigned.length} csomag. Kiosztatlan: {result.unassigned.length} csomag.</Alert>
    <TableContainer><Table size="small" aria-label="Automatikus kiosztás eredménye">
      <TableHead><TableRow><TableCell>Csomag</TableCell><TableCell>Futár / indok</TableCell></TableRow></TableHead>
      <TableBody>{result.assigned.map((item) => <TableRow key={item.id}><TableCell>{item.trackingNumber}</TableCell><TableCell>{getCourierName(couriers, item.courierId)}</TableCell></TableRow>)}
        {result.unassigned.map((item) => <TableRow key={item.id}><TableCell>{item.trackingNumber}</TableCell><TableCell>{item.reason}</TableCell></TableRow>)}</TableBody>
    </Table></TableContainer><Button onClick={onClose}>Eredmény bezárása</Button>
  </Stack>;
}
