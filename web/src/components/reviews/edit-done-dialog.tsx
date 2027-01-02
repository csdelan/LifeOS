import { useState } from "react";
import { DidItForm } from "@/components/create/did-it-form";
import { FormDialog } from "@/components/primitives/form-dialog";
import { DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import type { DoneItem } from "@/lib/features/done/types";

/** Corrects something logged (CAP-7). Mounted while it's open, so it starts from the entry as it is. */
export function EditDoneDialog({ entry, onClose }: { entry: DoneItem; onClose: () => void }) {
  const [text, setText] = useState(entry.title);
  return (
    <FormDialog open onOpenChange={(open) => (open ? null : onClose())} className="sm:max-w-md" showCloseButton={false}>
      <DialogHeader>
        <DialogTitle>Edit what you did</DialogTitle>
        <DialogDescription>Change the words, the day or what it was about.</DialogDescription>
      </DialogHeader>
      <DidItForm text={text} onText={setText} entry={entry} onDone={onClose} onDiscard={onClose} />
    </FormDialog>
  );
}
