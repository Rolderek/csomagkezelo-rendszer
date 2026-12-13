export function packageValues(item = {}) {
  return {
    senderName: item.senderName || "", senderAddress: item.senderAddress || "",
    senderPhoneNumber: item.senderPhoneNumber || "", recipientName: item.recipientName || "",
    recipientAddress: item.recipientAddress || "", recipientPhoneNumber: item.recipientPhoneNumber || "",
    recipientEmail: item.recipientEmail || "", value: item.value ?? 0, weight: item.weight ?? "",
    size: item.size || "M", pickupDate: item.pickupDate?.slice(0, 10) || "",
    pickupSlot: item.pickupSlot || "09:00-12:00",
  };
}

export function packagePayload(values) {
  return { ...values, value: Number(values.value), weight: Number(values.weight) };
}
