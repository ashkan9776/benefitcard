import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";
import { LoginForm } from "./login-form";

describe("LoginForm", () => {
  it("shows a validation error and does not submit an invalid mobile", async () => {
    const onSubmit = vi.fn();
    render(<LoginForm onSubmit={onSubmit} />);
    await userEvent.type(screen.getByLabelText("شماره موبایل"), "12345");
    await userEvent.click(screen.getByRole("button", { name: /دریافت کد تأیید/ }));
    expect(await screen.findByRole("alert")).toHaveTextContent("معتبر نیست");
    expect(onSubmit).not.toHaveBeenCalled();
  });

  it("submits the normalized mobile (Persian digits accepted)", async () => {
    const onSubmit = vi.fn();
    render(<LoginForm onSubmit={onSubmit} />);
    await userEvent.type(screen.getByLabelText("شماره موبایل"), "۰۹۱۲۳۴۵۶۷۸۹");
    await userEvent.click(screen.getByRole("button", { name: /دریافت کد تأیید/ }));
    await waitFor(() => expect(onSubmit).toHaveBeenCalledWith("09123456789"));
  });

  it("renders a server error", () => {
    render(<LoginForm onSubmit={vi.fn()} serverError="تعداد درخواست‌ها زیاد است" />);
    expect(screen.getByRole("alert")).toHaveTextContent("تعداد درخواست‌ها زیاد است");
  });
});
