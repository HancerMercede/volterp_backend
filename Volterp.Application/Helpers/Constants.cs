namespace Volterp.Application.Helpers;

public static class Constants
{
    public const string CodeRequiredMessage = "The code is required.";
    public const string CodeAlreadyInUseMessage = "The code is already in use.";
    public const string ParentNotFoundMessage = "The parent account not found.";
    public const string ChildCodeMustStartWithParentMessage = "The child code must start with the parent code.";
    public const string AccountNotFoundMessage = "Account not found.";
    public const string AccountHasChildrenMessage = "The account cannot be deleted because it has child accounts.";
    public const string AccountCannotBeItsOwnParentMessage = "The account cannot be its own parent.";
    public const string AccountHasJournalLinesMessage = "The account cannot be deleted because it has journal entries.";
    public const string AccountCannotBeUnpostableMessage = "The account cannot be made non-postable because it has journal entries.";
    public const string NameRequiredMessage ="The name is required.";
    
    public const string IdMustNotBeEmptyMessage = "The id must not be empty.";

    public const string JournalEntryNotFoundMessage = "The journal entry was not found.";
    public const string JournalEntryNeedsTwoLinesMessage = "The entry must have at least two lines.";
    public const string JournalLineCannotCarryNegativeAmountMessage = "A line cannot carry a negative amount.";
    public const string JournalLineCannotCarryBothSidesMessage = "A line cannot carry a debit and a credit at the same time.";
    public const string JournalLineMustCarryOneSideMessage = "A line must carry a debit or a credit greater than zero.";
    public const string JournalEntryMustBalanceMessage = "The total debit must equal the total credit.";
    public const string JournalAccountNotFoundMessage = "One of the accounts of the entry does not exist in this company.";
    public const string JournalAccountNotPostableMessage = "The account {0} is not postable.";
    public const string JournalAccountNotActiveMessage = "The account {0} is not active.";
    public const string JournalEntryAlreadyExistsForSourceMessage = "An entry already exists for this source.";
    public const string JournalEntryCannotBeReversedMessage = "An entry cannot be created as reversed.";
    public const string JournalEntryCannotBecomeReversedMessage = "An entry cannot be changed to reversed.";
    public const string JournalPostedEntryCannotBeEditedMessage = "A posted entry cannot be edited; reverse it instead.";
    public const string JournalPostedEntryCannotBeDeletedMessage = "A posted entry cannot be deleted; reverse it instead.";
    public const string JournalOnlyPostedEntriesCanBeReversedMessage = "Only a posted entry can be reversed.";
    public const string JournalEntryAlreadyReversedMessage = "The entry was already reversed.";
    public const string JournalEntryWasModifiedMessage = "The entry was modified by another user. Reload it and try again.";
    public const string JournalEntrySourceMustBeManualMessage = "A manual entry cannot declare another source.";

    public const string SaleCannotBeCancelledMessage = "A sale cannot be cancelled through this request.";
    public const string SaleCompletedCannotBeEditedMessage = "A completed sale cannot be edited because it has a posted journal entry.";
    public const string SaleCompletedCannotBeDeletedMessage = "A completed sale cannot be deleted because it has a posted journal entry.";
    public const string SaleCancelledCannotBeChangedMessage = "A cancelled sale cannot be edited or deleted.";
    public const string SaleVoidRequiresCompletedMessage = "Only a completed sale can be voided; a pending sale is deleted instead.";
    public const string SaleAlreadyVoidedMessage = "The sale was already voided.";
    public const string SaleVoidReasonRequiredMessage = "The reason of the void is required.";
    public const string SaleVoidMissingProductMessage = "The sale cannot be voided because one of its products no longer exists.";
    public const string SaleVoidEntryNotPostedMessage = "The sale has no posted journal entry to reverse.";
    public const string SalePostingAccountNotFoundMessage = "The account {0} does not exist in this company.";
    public const string AccountingReportPeriodRequiredMessage = "The report needs the period it covers: from and to are required.";
    public const string AccountingReportPeriodInvertedMessage = "The period must start before it ends.";

    public const string AccountingPeriodNotFoundMessage = "The accounting period was not found.";
    public const string AccountingPeriodRangeRequiredMessage = "The period needs the dates it covers: from and to are required.";
    public const string AccountingPeriodRangeInvalidMessage = "The period must start before it ends.";
    public const string AccountingPeriodAlreadyExistsMessage = "The period already exists for this company.";
    public const string AccountingPeriodOverlapsMessage =
        "The period overlaps the period from {0} to {1}. The periods of a company cannot share a day.";
    public const string AccountingPeriodAlreadyClosedMessage = "The period is already closed.";
    public const string AccountingPeriodNotClosedMessage = "The period is open; there is nothing to reopen.";
    public const string AccountingPeriodClosingEntryNotFoundMessage = "The period has no closing entry to reverse.";
    public const string AccountingPeriodClosingEntryAlreadyReversedMessage = "The closing entry of the period was already reversed.";
    public const string AccountingPeriodNoMovementsMessage = "The period has no movements to close.";
    public const string AccountingPeriodEquityAccountNotFoundMessage = "The equity account {0} does not exist in this company.";
    public const string AccountingPeriodReopenReasonRequiredMessage = "The reason of the reopen is required.";
    public const string JournalPeriodIsClosedMessage = "The period that covers {0} is closed; an entry cannot be dated inside it.";

    public const string CostCenterNotFoundMessage = "The cost centre was not found.";
    public const string CostCenterHasJournalLinesMessage = "The cost centre cannot be deleted because it has journal entries.";
    public const string JournalCostCenterNotFoundMessage = "One of the cost centres of the entry does not exist in this company.";
    public const string JournalCostCenterNotActiveMessage = "The cost centre {0} is not active.";

    public const string DgiiReportPeriodInvalidMessage = "The report needs the month it covers: the year and the month must be real.";
    public const string DgiiReportTaxpayerRncRequiredMessage = "The company has no RNC to file the report with.";

    public const string SalePaymentMethodInvalidMessage = "The form of payment is not valid.";
    public const string SaleAnnulmentTypeInvalidMessage = "The type of the annulment is not valid.";
    public const string SaleIncomeTypeInvalidMessage = "The type of income is not valid.";

    public const string SupplierTaxIdInvalidMessage = "The tax id of the supplier is not valid.";
    public const string PurchaseNcfInvalidMessage = "The NCF of the purchase is not valid.";
    public const string PurchasePaymentMethodInvalidMessage = "The form of payment is not valid.";
    public const string PurchaseKindInvalidMessage = "The kind of the purchase is not valid.";
    public const string PurchaseSupplyKindInvalidMessage = "The classification of the line is not valid.";
}
