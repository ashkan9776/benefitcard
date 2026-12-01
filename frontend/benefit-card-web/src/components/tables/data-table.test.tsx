import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { ApiError } from "@/lib/api/errors";
import { DataTable, type Column } from "./data-table";

type Row = { id: string; name: string };
const columns: Column<Row>[] = [{ id: "name", header: "نام", meta: { sortKey: "name" }, cell: ({ row }) => row.original.name }];

describe("DataTable", () => {
  it("shows skeleton rows while loading", () => {
    render(<DataTable columns={columns} data={undefined} getRowId={(r) => r.id} isLoading pageSize={5} />);
    expect(screen.getAllByTestId("skeleton-row").length).toBeGreaterThan(0);
  });

  it("shows the empty state", () => {
    render(<DataTable columns={columns} data={[]} getRowId={(r) => r.id} emptyTitle="هیچ کارتی نیست" />);
    expect(screen.getByText("هیچ کارتی نیست")).toBeInTheDocument();
  });

  it("shows the error state with a working retry", async () => {
    const onRetry = vi.fn();
    render(<DataTable columns={columns} data={undefined} getRowId={(r) => r.id} error={new ApiError(500, "SERVER_ERROR", "خطای سرور")} onRetry={onRetry} />);
    expect(screen.getByRole("alert")).toHaveTextContent("خطای سرور");
    await userEvent.click(screen.getByRole("button", { name: /تلاش مجدد/ }));
    expect(onRetry).toHaveBeenCalledOnce();
  });

  it("renders rows, paginates and toggles server sort", async () => {
    const onPage = vi.fn();
    const onSort = vi.fn();
    render(
      <DataTable columns={columns} data={[{ id: "1", name: "الف" }, { id: "2", name: "ب" }]} getRowId={(r) => r.id}
        total={45} page={1} pageSize={20} onPageChange={onPage} sort="name" order="desc" onSortChange={onSort} />,
    );
    expect(screen.getByText("الف")).toBeInTheDocument();
    await userEvent.click(screen.getByRole("button", { name: "صفحه بعد" }));
    expect(onPage).toHaveBeenCalledWith(2);
    expect(screen.getByRole("button", { name: "صفحه قبل" })).toBeDisabled();
    await userEvent.click(screen.getByRole("button", { name: /نام/ }));
    expect(onSort).toHaveBeenCalledWith("name", "asc");
  });

  it("supports page-level select-all", async () => {
    const onSel = vi.fn();
    render(<DataTable columns={columns} data={[{ id: "1", name: "الف" }, { id: "2", name: "ب" }]} getRowId={(r) => r.id} selectable selection={[]} onSelectionChange={onSel} />);
    await userEvent.click(screen.getByRole("checkbox", { name: "انتخاب همه" }));
    expect(onSel).toHaveBeenCalledWith(["1", "2"]);
  });
});
