"use client";

import { useRouter } from "next/navigation";
import { toast } from "sonner";
import { PageHeader, Section } from "@/components/common/page-header";
import { errorMessage } from "@/lib/api/errors";
import { useCreateCompany } from "../api";
import { CreateCompanyWizard } from "./company-form";

export function CompanyCreateView() {
  const create = useCreateCompany();
  const router = useRouter();
  return (
    <div className="mx-auto max-w-3xl">
      <PageHeader title="ثبت شرکت جدید" description="در سه مرحله اطلاعات شرکت و مدیر آن را وارد کنید." />
      <Section>
        <div className="p-5 sm:p-6">
          <CreateCompanyWizard pending={create.isPending} onSubmit={async (req) => {
            try {
              const c = await create.mutateAsync(req);
              toast.success(`شرکت «${c.name}» ثبت شد.`);
              router.push(`/admin/companies/${c.id}`);
            } catch (e) {
              toast.error(errorMessage(e));
              throw e;
            }
          }} />
        </div>
      </Section>
    </div>
  );
}
