"use client";

import { Loader2, Pencil, Plus, Send } from "lucide-react";
import { keepPreviousData, useQuery } from "@tanstack/react-query";
import { useEffect, useState } from "react";
import { api } from "@/lib/api/client";
import { toast } from "sonner";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Switch } from "@/components/ui/switch";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { Textarea } from "@/components/ui/textarea";
import { Ltr, PageHeader, Section } from "@/components/common/page-header";
import { SmsStatusBadge, ToneBadgeLabel } from "./sms-bits";
import { useConfirm } from "@/components/forms/confirm-dialog";
import { FormField } from "@/components/forms/field";
import { JalaliDateInput } from "@/components/forms/jalali-date-input";
import { LookupSelect } from "@/components/forms/lookup-select";
import { SimpleSelect } from "@/components/forms/simple-select";
import { DataTable, type Column } from "@/components/tables/data-table";
import { useDebounced } from "@/hooks/use-debounced";
import { useListParams } from "@/hooks/use-list-params";
import { errorMessage } from "@/lib/api/errors";
import { P } from "@/lib/permissions";
import { usePermission } from "@/lib/permissions/guard";
import { formatDateTime, formatNumber } from "@/lib/utils/format";
import { SMS_CATEGORIES, SMS_STATUSES, smsCategoryLabel, smsStatusLabel } from "@/lib/utils/labels";
import { normalizeMobile } from "@/lib/validation/iran";
import type { SmsCategory, SmsMessage, SmsPreview, SmsStatus, SmsTemplate } from "@/types/api";
import { useSmsMessages, useSmsMutations, useSmsTemplates } from "../api";

type Recipient = "single-user" | "single-mobile" | "users" | "company" | "mobiles";

function Composer() {
  const { data: templates } = useSmsTemplates();
  const { send, bulk } = useSmsMutations();
  const confirm = useConfirm();
  const [recipient, setRecipient] = useState<Recipient>("single-user");
  const [userId, setUserId] = useState<string | null>(null);
  const [userIds, setUserIds] = useState<string[]>([]);
  const [companyId, setCompanyId] = useState<string | null>(null);
  const [mobile, setMobile] = useState("");
  const [mobiles, setMobiles] = useState("");
  const [templateCode, setTemplateCode] = useState<string | null>(null);
  const [body, setBody] = useState("");
  const dBody = useDebounced(body, 400);
  const previewUser = recipient === "single-user" ? userId : null;
  // Preview is side-effect free on the server, so it is modelled as a query keyed by its inputs.
  const { data: pv } = useQuery({
    queryKey: ["admin", "sms", "preview", templateCode, templateCode ? null : dBody, previewUser],
    queryFn: ({ signal }) => api.post<SmsPreview>("/admin/sms/preview", { templateCode, body: templateCode ? null : dBody, userId: previewUser }, signal),
    enabled: !!templateCode || dBody.trim().length > 0,
    placeholderData: keepPreviousData,
  });

  const mobileList = mobiles.split(/[\s,،;]+/).filter(Boolean);
  const valid =
    (templateCode || body.trim()) &&
    ((recipient === "single-user" && userId) || (recipient === "single-mobile" && normalizeMobile(mobile)) ||
      (recipient === "users" && userIds.length) || (recipient === "company" && companyId) || (recipient === "mobiles" && mobileList.length));

  function submit() {
    const content = { templateCode, body: templateCode ? null : body.trim() };
    const isBulk = recipient === "users" || recipient === "company" || recipient === "mobiles";
    const count = recipient === "users" ? userIds.length : recipient === "mobiles" ? mobileList.length : null;
    confirm.ask(
      {
        title: isBulk ? "ارسال پیامک گروهی" : "ارسال پیامک",
        description: isBulk
          ? `پیامک${count ? ` برای ${formatNumber(count)} گیرنده` : " برای همه اعضای فعال شرکت انتخاب‌شده"} در صف ارسال قرار می‌گیرد. این عملیات قابل بازگشت نیست.`
          : "پیامک بلافاصله ارسال می‌شود.",
        confirmLabel: "ارسال",
      },
      async () => {
        try {
          if (recipient === "single-user") await send.mutateAsync({ userId, ...content });
          else if (recipient === "single-mobile") await send.mutateAsync({ mobile: normalizeMobile(mobile), ...content });
          else {
            const r = await bulk.mutateAsync({ recipientType: recipient, userIds: recipient === "users" ? userIds : null, companyId: recipient === "company" ? companyId : null, mobiles: recipient === "mobiles" ? mobileList : null, ...content });
            toast.success(`${formatNumber(r.recipientCount)} پیامک در صف ارسال قرار گرفت${r.skippedCount ? ` (${formatNumber(r.skippedCount)} گیرنده نامعتبر حذف شد)` : ""}.`);
            return;
          }
          toast.success("پیامک ارسال شد.");
        } catch (e) { toast.error(errorMessage(e)); throw e; }
      },
    );
  }

  return (
    <div className="grid gap-6 lg:grid-cols-[1fr_340px]">
      <Section title="نوشتن پیامک">
        <div className="space-y-4 p-5">
          <FormField id="sms-recipient" label="گیرنده">
            <SimpleSelect id="sms-recipient" value={recipient} onChange={(v) => v && setRecipient(v)} options={[
              { value: "single-user", label: "یک کاربر" }, { value: "single-mobile", label: "یک شماره موبایل" },
              { value: "users", label: "چند کاربر" }, { value: "company", label: "همه اعضای یک شرکت" }, { value: "mobiles", label: "فهرست شماره‌ها" },
            ]} />
          </FormField>
          {recipient === "single-user" && <FormField id="sms-user" label="کاربر"><LookupSelect id="sms-user" endpoint="/admin/lookups/users" value={userId} onChange={setUserId} /></FormField>}
          {recipient === "single-mobile" && <FormField id="sms-mobile" label="موبایل"><Input id="sms-mobile" dir="ltr" className="ltr-num" value={mobile} onChange={(e) => setMobile(e.target.value)} /></FormField>}
          {recipient === "users" && (
            <FormField id="sms-users" label={`کاربران (${formatNumber(userIds.length)})`}>
              <LookupSelect id="sms-users" endpoint="/admin/lookups/users" value={null} onChange={(v) => v && !userIds.includes(v) && setUserIds([...userIds, v])} placeholder="افزودن کاربر…" />
              {userIds.length > 0 && <Button variant="link" size="xs" onClick={() => setUserIds([])}>پاک کردن فهرست</Button>}
            </FormField>
          )}
          {recipient === "company" && <FormField id="sms-company" label="شرکت"><LookupSelect id="sms-company" endpoint="/admin/lookups/companies" value={companyId} onChange={setCompanyId} /></FormField>}
          {recipient === "mobiles" && (
            <FormField id="sms-mobiles" label={`شماره‌ها (${formatNumber(mobileList.length)})`} description="با فاصله، ویرگول یا خط جدید جدا کنید.">
              <Textarea id="sms-mobiles" dir="ltr" rows={4} className="ltr-num" value={mobiles} onChange={(e) => setMobiles(e.target.value)} />
            </FormField>
          )}
          <FormField id="sms-template" label="قالب">
            <SimpleSelect id="sms-template" allLabel="بدون قالب (متن دلخواه)" value={templateCode} onChange={setTemplateCode}
              options={(templates ?? []).filter((t) => t.isActive).map((t) => ({ value: t.code, label: t.name }))} />
          </FormField>
          {!templateCode && (
            <FormField id="sms-body" label="متن پیامک" description="متغیرهای مجاز: {name} {company} {signature}">
              <Textarea id="sms-body" rows={5} maxLength={700} value={body} onChange={(e) => setBody(e.target.value)} />
            </FormField>
          )}
          <div className="flex justify-end">
            <Button disabled={!valid || send.isPending || bulk.isPending} onClick={submit}>{(send.isPending || bulk.isPending) ? <Loader2 className="animate-spin" /> : <Send />} ارسال</Button>
          </div>
        </div>
      </Section>
      <Section title="پیش‌نمایش">
        <div className="p-5">
          {pv && (templateCode || body.trim()) ? (
            <div className="space-y-3">
              <div className="mx-auto max-w-64 rounded-2xl rounded-ee-sm bg-muted p-3 text-sm leading-relaxed whitespace-pre-wrap">{pv.text}</div>
              <div className="flex justify-between text-xs text-muted-foreground"><span>{formatNumber(pv.characters)} نویسه</span><span>{formatNumber(pv.segments)} بخش پیامک</span></div>
            </div>
          ) : <p className="text-sm text-muted-foreground">قالب یا متن را وارد کنید تا پیش‌نمایش نمایش داده شود.</p>}
        </div>
      </Section>
      {confirm.dialog}
    </div>
  );
}

function History() {
  const { params, set, query } = useListParams();
  const { data, isLoading, isFetching, error, refetch } = useSmsMessages(query);
  const f = params.filters;
  const columns: Column<SmsMessage>[] = [
    { id: "date", header: "تاریخ", cell: ({ row }) => <span className="tabular whitespace-nowrap">{formatDateTime(row.original.createdAt)}</span> },
    { id: "mobile", header: "موبایل", cell: ({ row }) => <Ltr>{row.original.mobile}</Ltr> },
    { id: "user", header: "کاربر", cell: ({ row }) => row.original.userName ?? "—" },
    { id: "category", header: "دسته", cell: ({ row }) => <ToneBadgeLabel>{smsCategoryLabel[row.original.category]}</ToneBadgeLabel> },
    { id: "body", header: "متن", cell: ({ row }) => <span className="block max-w-72 truncate text-xs text-muted-foreground" title={row.original.body}>{row.original.body}</span> },
    { id: "status", header: "وضعیت", cell: ({ row }) => <div className="space-y-0.5"><SmsStatusBadge status={row.original.status} />{row.original.lastError && <div className="max-w-40 truncate text-[11px] text-danger" title={row.original.lastError}>{row.original.lastError}</div>}</div> },
    { id: "provider", header: "سرویس‌دهنده", cell: ({ row }) => <span className="text-xs">{row.original.provider ?? "—"} ({formatNumber(row.original.attempts)})</span> },
    { id: "delivered", header: "تحویل", cell: ({ row }) => <span className="tabular text-xs">{formatDateTime(row.original.deliveredAt)}</span> },
  ];
  return (
    <DataTable columns={columns} data={data?.items} getRowId={(r) => r.id} total={data?.totalCount}
      page={params.page} pageSize={params.pageSize} onPageChange={(page) => set({ page })} onPageSizeChange={(pageSize) => set({ pageSize })}
      isLoading={isLoading} isFetching={isFetching} error={error} onRetry={() => refetch()}
      search={{ value: params.search, onChange: (search) => set({ search }), placeholder: "موبایل یا متن…" }}
      toolbar={<>
        <SimpleSelect className="w-36" allLabel="همه وضعیت‌ها" value={f.status as SmsStatus | undefined} onChange={(v) => set({ filters: { status: v } })} options={SMS_STATUSES.map((s) => ({ value: s, label: smsStatusLabel[s] }))} />
        <SimpleSelect className="w-36" allLabel="همه دسته‌ها" value={f.category as SmsCategory | undefined} onChange={(v) => set({ filters: { category: v } })} options={SMS_CATEGORIES.map((s) => ({ value: s, label: smsCategoryLabel[s] }))} />
        <JalaliDateInput className="w-36" placeholder="از تاریخ" value={f.from} onChange={(v) => set({ filters: { from: v } })} />
        <JalaliDateInput className="w-36" placeholder="تا تاریخ" value={f.to} onChange={(v) => set({ filters: { to: v } })} />
      </>}
      emptyTitle="پیامکی ثبت نشده است" storageKey="admin-sms"
      mobileRow={(m) => (
        <div className="space-y-1">
          <div className="flex justify-between gap-2"><Ltr className="text-sm">{m.mobile}</Ltr><SmsStatusBadge status={m.status} /></div>
          <p className="line-clamp-2 text-xs text-muted-foreground">{m.body}</p>
          <div className="text-[11px] text-muted-foreground">{formatDateTime(m.createdAt)}</div>
        </div>
      )} />
  );
}

function TemplateDialog({ template, open, onOpenChange }: { template: SmsTemplate | null; open: boolean; onOpenChange: (o: boolean) => void }) {
  const { upsertTemplate } = useSmsMutations();
  const [v, setV] = useState({ code: "", name: "", body: "", category: "Manual" as SmsCategory, isActive: true });
  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect -- reset form when the dialog opens for a different template
    if (open) setV(template ? { code: template.code, name: template.name, body: template.body, category: template.category, isActive: template.isActive } : { code: "", name: "", body: "", category: "Manual", isActive: true });
  }, [open, template]);
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{template ? "ویرایش قالب" : "قالب جدید"}</DialogTitle>
          <DialogDescription>متغیرها: {"{name} {company} {card} {expiry} {status} {signature}"}</DialogDescription>
        </DialogHeader>
        <div className="grid gap-4 sm:grid-cols-2">
          <FormField id="t-code" label="کد" required><Input id="t-code" dir="ltr" disabled={template?.isSystem} value={v.code} onChange={(e) => setV({ ...v, code: e.target.value.toUpperCase() })} /></FormField>
          <FormField id="t-name" label="نام" required><Input id="t-name" value={v.name} onChange={(e) => setV({ ...v, name: e.target.value })} /></FormField>
          <FormField id="t-cat" label="دسته"><SimpleSelect id="t-cat" value={v.category} onChange={(c) => c && setV({ ...v, category: c })} options={SMS_CATEGORIES.filter((c) => c !== "Otp").map((c) => ({ value: c, label: smsCategoryLabel[c] }))} /></FormField>
          <label className="flex items-center gap-2 self-end pb-2 text-sm"><Switch checked={v.isActive} onCheckedChange={(c) => setV({ ...v, isActive: c })} /> فعال</label>
          <FormField id="t-body" label="متن" required className="sm:col-span-2"><Textarea id="t-body" rows={5} maxLength={700} value={v.body} onChange={(e) => setV({ ...v, body: e.target.value })} /></FormField>
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={() => onOpenChange(false)}>انصراف</Button>
          <Button disabled={!v.code || !v.name || !v.body || upsertTemplate.isPending} onClick={async () => {
            try { await upsertTemplate.mutateAsync({ id: template?.id, ...v }); toast.success("قالب ذخیره شد."); onOpenChange(false); }
            catch (e) { toast.error(errorMessage(e)); }
          }}>{upsertTemplate.isPending && <Loader2 className="animate-spin" />} ذخیره</Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function Templates() {
  const { data, isLoading, error, refetch } = useSmsTemplates();
  const [editing, setEditing] = useState<SmsTemplate | null>(null);
  const [open, setOpen] = useState(false);
  const canManage = usePermission(P.settingsManage);
  const columns: Column<SmsTemplate>[] = [
    { id: "code", header: "کد", cell: ({ row }) => <Ltr className="font-mono text-xs">{row.original.code}</Ltr> },
    { id: "name", header: "نام", cell: ({ row }) => <span className="font-medium">{row.original.name}{row.original.isSystem && <span className="ms-2 text-[11px] text-muted-foreground">(سیستمی)</span>}</span> },
    { id: "category", header: "دسته", cell: ({ row }) => smsCategoryLabel[row.original.category] },
    { id: "body", header: "متن", cell: ({ row }) => <span className="block max-w-96 truncate text-xs text-muted-foreground">{row.original.body}</span> },
    { id: "active", header: "فعال", cell: ({ row }) => (row.original.isActive ? "بله" : "خیر") },
    ...(canManage ? [{ id: "actions", header: "", cell: ({ row }) => <Button variant="ghost" size="icon-sm" aria-label="ویرایش" onClick={() => { setEditing(row.original); setOpen(true); }}><Pencil /></Button> } as Column<SmsTemplate>] : []),
  ];
  return (
    <>
      <DataTable columns={columns} data={data} getRowId={(r) => r.id} isLoading={isLoading} error={error} onRetry={() => refetch()}
        toolbar={canManage ? <Button size="sm" onClick={() => { setEditing(null); setOpen(true); }}><Plus /> قالب جدید</Button> : undefined} emptyTitle="قالبی تعریف نشده است" />
      <TemplateDialog template={editing} open={open} onOpenChange={setOpen} />
    </>
  );
}

export function SmsView() {
  const canSend = usePermission(P.smsSend);
  return (
    <div>
      <PageHeader title="پیامک" description="ارسال تکی و گروهی، قالب‌ها و سابقه تحویل" />
      <Tabs defaultValue={canSend ? "compose" : "history"}>
        <TabsList>
          {canSend && <TabsTrigger value="compose">ارسال</TabsTrigger>}
          <TabsTrigger value="history">سابقه ارسال</TabsTrigger>
          <TabsTrigger value="templates">قالب‌ها</TabsTrigger>
        </TabsList>
        {canSend && <TabsContent value="compose" className="pt-4"><Composer /></TabsContent>}
        <TabsContent value="history" className="pt-4"><History /></TabsContent>
        <TabsContent value="templates" className="pt-4"><Templates /></TabsContent>
      </Tabs>
    </div>
  );
}
