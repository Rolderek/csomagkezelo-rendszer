import { Button, Table, TableBody, TableCell, TableContainer, TableHead, TableRow } from "@mui/material";
import { Link } from "react-router";
import { getCourierName, statusLabels } from "./warehouseHelpers";

export default function WarehousePackageTable({ packages, couriers, waitingIds, disabled, onAction }) {
  function actionFor(item) {
    if (item.canReceive) { return { kind: "receive", label: "Bevételezés" }; }
    if (item.currentStatus === "PreBooked" && !item.courierId) { return { kind: "pickup", label: "Felvétel kiosztása" }; }
    if (waitingIds.has(item.id)) { return { kind: "delivery", label: "Kiszállítás kiosztása" }; }
    if (item.canReassign) { return { kind: "reassign", label: "Futár módosítása" }; }
    return null;
  }

  return (
    <TableContainer><Table size="small" sx={{ minWidth: 1000 }} aria-label="Raktári csomagok">
      <TableHead><TableRow>{["Csomag / felvétel", "Feladó", "Címzett", "Méret / tömeg", "Állapot", "Futár", "Művelet"].map((title) => <TableCell key={title}>{title}</TableCell>)}</TableRow></TableHead>
      <TableBody>{packages.map((item) => {
        const action = actionFor(item);
        return <TableRow key={item.id}>
          <TableCell><Link to={`/?trackingNumber=${encodeURIComponent(item.trackingNumber)}`}>{item.trackingNumber}</Link><br />{item.pickupDate?.slice(0, 10)} {item.pickupSlot}</TableCell>
          <TableCell>{item.senderName}<br />{item.senderAddress}<br />{item.senderPhoneNumber}</TableCell>
          <TableCell>{item.recipientName}<br />{item.recipientAddress}<br />{item.recipientPhoneNumber}</TableCell>
          <TableCell>{item.size}<br />{Number(item.weight).toLocaleString("hu-HU")} g</TableCell>
          <TableCell>{statusLabels[item.currentStatus] || item.currentStatus}</TableCell><TableCell>{getCourierName(couriers, item.courierId)}</TableCell>
          <TableCell>{action ? <Button disabled={disabled} onClick={() => onAction(item, action.kind)}>{action.label}</Button> : "Nincs művelet"}</TableCell>
        </TableRow>;
      })}{packages.length === 0 && <TableRow><TableCell colSpan={7}>Nincs ilyen csomag.</TableCell></TableRow>}</TableBody>
    </Table></TableContainer>
  );
}
