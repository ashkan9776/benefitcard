import { screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { makeUser, renderWithClient } from "@/test/utils";
import { P } from "./index";
import { RequirePermission } from "./guard";

describe("RequirePermission", () => {
  it("renders children only when the permission is granted", () => {
    renderWithClient(
      <>
        <RequirePermission permission={P.cardsAssign}><button>assign</button></RequirePermission>
        <RequirePermission permission={P.auditRead} fallback={<span>no-audit</span>}><button>audit</button></RequirePermission>
      </>,
      makeUser({ permissions: [P.cardsAssign] }),
    );
    expect(screen.getByRole("button", { name: "assign" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "audit" })).not.toBeInTheDocument();
    expect(screen.getByText("no-audit")).toBeInTheDocument();
  });

  it("supports any/all modes and hides everything when there is no user", () => {
    renderWithClient(
      <>
        <RequirePermission permission={[P.cardsRead, P.auditRead]} mode="any"><span>any-ok</span></RequirePermission>
        <RequirePermission permission={[P.cardsRead, P.auditRead]}><span>all-ok</span></RequirePermission>
      </>,
      makeUser({ permissions: [P.cardsRead] }),
    );
    expect(screen.getByText("any-ok")).toBeInTheDocument();
    expect(screen.queryByText("all-ok")).not.toBeInTheDocument();
  });

  it("hides when the current user is not loaded", () => {
    renderWithClient(<RequirePermission permission={P.cardsRead}><span>secret</span></RequirePermission>);
    expect(screen.queryByText("secret")).not.toBeInTheDocument();
  });
});
