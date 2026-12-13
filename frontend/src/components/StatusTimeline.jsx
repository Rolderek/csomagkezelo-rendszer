import { Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography } from "@mui/material";
import { statusLabels } from "./warehouse/warehouseHelpers";
import { dateTime } from "../utils/display";

export default function StatusTimeline({ result }) {
  if (!result) { return <Typography variant="body2">A keresés után itt jelennek meg a rögzített állomások.</Typography>; }
  return (
    <>
      <Typography>Aktuális állapot: {statusLabels[result.currentStatus] || result.currentStatus}</Typography>
      <TableContainer>
        <Table size="small" aria-label="Csomag állomásai">
          <TableHead><TableRow><TableCell>Időpont</TableCell><TableCell>Állapot</TableCell><TableCell>Leírás</TableCell></TableRow></TableHead>
          <TableBody>{(result.history || []).map((item, index) => <TableRow key={item.id || index}>
            <TableCell>{dateTime(item.changedAt)}</TableCell><TableCell>{statusLabels[item.status] || item.status}</TableCell>
            <TableCell>{item.description || "—"}</TableCell>
          </TableRow>)}</TableBody>
        </Table>
      </TableContainer>
    </>
  );
}
