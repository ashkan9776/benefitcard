namespace BenefitCard.Domain.Enums;

public enum CompanyType { Individual = 1, Legal = 2 }

/// <summary>
/// Card lifecycle. "Assigned" is not a status: assignment is tracked via CompanyId / AssignedUserId
/// so that a card can be assigned while Created, and keeps its assignment while Active/Suspended.
/// </summary>
public enum CardStatus { Created = 1, Active = 2, Suspended = 3, Expired = 4, Cancelled = 5 }

public enum TransactionType { Purchase = 1, Refund = 2, Charge = 3, Adjustment = 4 }

public enum TransactionStatus { Pending = 1, Completed = 2, Failed = 3, Reversed = 4 }

public enum OtpPurpose { Login = 1 }

/// <summary>System roles are granted directly to a user; Company roles only through a membership.</summary>
public enum RoleScope { System = 1, Company = 2 }

public enum SmsStatus { Queued = 1, Sent = 2, Delivered = 3, Failed = 4, Undeliverable = 5 }

public enum SmsCategory { Otp = 1, CardAssignment = 2, CardActivation = 3, CardInfo = 4, Expiration = 5, Transaction = 6, Balance = 7, Manual = 8, Bulk = 9 }

public enum ImportJobStatus { Validated = 1, Queued = 2, Processing = 3, Completed = 4, Failed = 5, Cancelled = 6 }

public enum ImportRowStatus { Valid = 1, Invalid = 2, Imported = 3, Skipped = 4, Failed = 5 }

public enum AssignmentAction { AssignedToCompany = 1, AssignedToUser = 2, UnassignedFromUser = 3, UnassignedFromCompany = 4 }

public enum AuditResult { Success = 1, Failure = 2, Denied = 3 }
