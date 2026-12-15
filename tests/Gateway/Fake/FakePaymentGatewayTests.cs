using ArturRios.Billing.Gateway;

namespace ArturRios.Billing.Testing.Tests.Gateway.Fake;

[Trait("Category", "Unit")]
public class FakePaymentGatewayTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static SavedMethodCharge Charge(string key = "key-1", string currency = "BRL", string reference = "order-1",
        string method = "pm_1") => new()
        {
            MethodToken = method,
            CustomerToken = "cus_1",
            Amount = new Money(1990, currency),
            Reference = reference,
            IdempotencyKey = key
        };

    private static CardConfirmationRequest Confirmation(CardEntryModes mode, string key = "key-c",
        string currency = "BRL", string entryToken = "entry_1") => new()
        {
            EntryToken = entryToken,
            Amount = new Money(mode == CardEntryModes.Save ? 0 : 1990, currency),
            Mode = mode,
            Reference = "order-c",
            IdempotencyKey = key,
            CustomerToken = "cus_1"
        };

    [Fact]
    public void GivenNoArguments_WhenTheFakeIsCreated_ThenItIsTheFakeCompanyInBrlAndUsd()
    {
        // When
        var fake = new FakePaymentGateway();

        // Then
        Assert.Equal("fake", fake.Company);
        Assert.True(fake.Currencies.SetEquals(["BRL", "USD"]));
    }

    [Fact]
    public void GivenACompanyAndCurrencies_WhenTheFakeIsCreated_ThenItHasThem()
    {
        // When
        var fake = new FakePaymentGateway("stripe-fake", ["brl"]);

        // Then
        Assert.Equal("stripe-fake", fake.Company);
        Assert.True(fake.Currencies.SetEquals(["BRL"]));
    }

    [Fact]
    public void GivenTheFake_WhenItsInterfacesAreRead_ThenItIsACardAndAPixGateway()
    {
        // When
        var fake = new FakePaymentGateway();

        // Then
        Assert.IsAssignableFrom<ICardGateway>(fake);
        Assert.IsAssignableFrom<IPixGateway>(fake);
    }

    [Fact]
    public async Task GivenNothingScripted_WhenASavedMethodIsCharged_ThenItSucceedsWithAGeneratedSucceededPayment()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.ChargeSavedMethodAsync(Charge(), Token);

        // Then
        Assert.Equal(GatewayOutcomes.Succeeded, result.Outcome);
        Assert.False(string.IsNullOrEmpty(result.Value!.PaymentId));
        Assert.Equal(GatewayPaymentStates.Succeeded, result.Value.State);
        Assert.Equal(new Money(1990, "BRL"), result.Value.Amount);
        Assert.Equal("pm_1", result.Value.MethodToken);
    }

    [Fact]
    public async Task GivenACall_WhenItIsAnswered_ThenItIsRecordedWithItsOperationRequestAndKey()
    {
        // Given
        var fake = new FakePaymentGateway();
        var charge = Charge();

        // When
        await fake.ChargeSavedMethodAsync(charge, Token);

        // Then
        var call = Assert.Single(fake.Calls);
        Assert.Equal(GatewayOperations.ChargeSavedMethod, call.Operation);
        Assert.Same(charge, call.Request);
        Assert.Equal("key-1", call.IdempotencyKey);
        Assert.True(call.ReachedCompany);
        Assert.True(call.MovedMoney);
    }

    [Fact]
    public async Task GivenAScriptedDecline_WhenTheNextChargeIsMade_ThenItAnswersTheScriptAndMovesNoMoney()
    {
        // Given
        var fake = new FakePaymentGateway("stripe-fake", ["BRL", "USD"]);
        fake.Script(GatewayOperations.ChargeSavedMethod, GatewayResult<GatewayPayment>.Declined("card_declined"));

        // When
        var first = await fake.ChargeSavedMethodAsync(Charge("key-1"), Token);
        var second = await fake.ChargeSavedMethodAsync(Charge("key-2"), Token);

        // Then
        Assert.Equal("card_declined", first.Code);
        Assert.Equal(GatewayOutcomes.Succeeded, second.Outcome);
        Assert.Equal([false, true], fake.Calls.Select(call => call.MovedMoney));
    }

    [Fact]
    public async Task GivenScriptsForAnOperation_WhenItIsCalled_ThenTheyAreAnsweredInTheOrderTheyWereQueued()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.CheckCredentials, GatewayResult<bool>.Declined("invalid_key"));
        fake.Script(GatewayOperations.CheckCredentials, GatewayResult<bool>.Unavailable(outcomeUnknown: false));

        // When
        var first = await fake.CheckCredentialsAsync(Token);
        var second = await fake.CheckCredentialsAsync(Token);
        var third = await fake.CheckCredentialsAsync(Token);

        // Then
        Assert.Equal(GatewayOutcomes.Declined, first.Outcome);
        Assert.Equal(GatewayOutcomes.Unavailable, second.Outcome);
        Assert.True(third.Value);
    }

    [Fact]
    public void GivenAResultOfTheWrongTypeForTheOperation_WhenItIsScripted_ThenItThrows()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When / Then
        Assert.Throws<ArgumentException>(() =>
            fake.Script(GatewayOperations.ChargeSavedMethod, GatewayResult<bool>.Succeeded(true)));
        Assert.Throws<ArgumentException>(() =>
            fake.Script(GatewayOperations.ReadNotification, GatewayResult<bool>.Succeeded(true)));
        Assert.Throws<ArgumentNullException>(() =>
            fake.Script<bool>(GatewayOperations.CheckCredentials, null!));
    }

    [Fact]
    public async Task GivenARequestTheLibraryRefuses_WhenItIsMade_ThenItIsDeclinedWithTheCodeAndReachesNoCompany()
    {
        // Given
        var fake = new FakePaymentGateway(currencies: ["BRL"]);
        fake.Script(GatewayOperations.ChargeSavedMethod, GatewayResult<GatewayPayment>.Declined("card_declined"));

        // When
        var result = await fake.ChargeSavedMethodAsync(Charge(currency: "EUR"), Token);
        var next = await fake.ChargeSavedMethodAsync(Charge("key-2"), Token);

        // Then: the script is still there for the next call
        Assert.Equal(GatewayErrorCodes.CurrencyNotSupported, result.Code);
        Assert.Equal("card_declined", next.Code);
        Assert.False(fake.Calls[0].ReachedCompany);
        Assert.False(fake.Calls[0].MovedMoney);
    }

    [Fact]
    public async Task GivenARepeatedIdempotencyKey_WhenTheChargeIsMadeAgain_ThenItAnswersTheFirstResultAndMovesNoMoney()
    {
        // Given
        var fake = new FakePaymentGateway();
        var first = await fake.ChargeSavedMethodAsync(Charge("key-1"), Token);
        fake.Script(GatewayOperations.ChargeSavedMethod, GatewayResult<GatewayPayment>.Declined("card_declined"));

        // When
        var repeat = await fake.ChargeSavedMethodAsync(Charge("key-1"), Token);

        // Then
        Assert.Same(first, repeat);
        Assert.Equal([true, false], fake.Calls.Select(call => call.MovedMoney));
        Assert.Equal("card_declined", (await fake.ChargeSavedMethodAsync(Charge("key-2"), Token)).Code);
    }

    [Fact]
    public async Task GivenACardIssuedInBrazil_WhenItIsChargedInUsd_ThenItIsDeclinedWithNoMoneyMoved()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.SetIssuerCountry("pm_1", "br");

        // When
        var usd = await fake.ChargeSavedMethodAsync(Charge("key-1", "USD"), Token);
        var brl = await fake.ChargeSavedMethodAsync(Charge("key-2", "BRL"), Token);

        // Then
        Assert.Equal(GatewayErrorCodes.CardCurrencyMismatch, usd.Code);
        Assert.Equal(GatewayOutcomes.Succeeded, brl.Outcome);
        Assert.False(fake.Calls[0].MovedMoney);
        Assert.False(fake.Calls[0].ReachedCompany);
    }

    [Fact]
    public async Task GivenAnEntryTokenIssuedInBrazil_WhenTheCardIsConfirmedInUsd_ThenItIsDeclined()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.SetIssuerCountry("entry_1", "BR");

        // When
        var result = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Pay, currency: "USD"), Token);

        // Then
        Assert.Equal(GatewayErrorCodes.CardCurrencyMismatch, result.Code);
    }

    [Fact]
    public async Task GivenAnEntryTokenIssuedInBrazil_WhenTheCardIsSavedWithNoAmountInUsd_ThenItIsSavedWithItsCountry()
    {
        // Given: saving moves no money, so the currency rule does not apply
        var fake = new FakePaymentGateway();
        fake.SetIssuerCountry("entry_1", "BR");

        // When
        var result = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save, currency: "USD"), Token);

        // Then
        Assert.Equal(GatewayOutcomes.Succeeded, result.Outcome);
        Assert.Equal("BR", result.Value!.Method!.IssuerCountry);
    }

    [Theory]
    [InlineData(CardEntryModes.Pay, true, false)]
    [InlineData(CardEntryModes.PayAndSave, true, true)]
    [InlineData(CardEntryModes.Save, false, true)]
    public async Task GivenNothingScripted_WhenACardIsConfirmed_ThenItAnswersWhatItsModeMakes(CardEntryModes mode,
        bool payment, bool method)
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.ConfirmCardAsync(Confirmation(mode), Token);

        // Then
        var confirmation = result.Value!;
        Assert.False(string.IsNullOrEmpty(confirmation.ConfirmationId));
        Assert.Equal(payment, confirmation.Payment is not null);
        Assert.Equal(method, confirmation.Method is not null);
        if (method)
        {
            Assert.Equal("cus_1", confirmation.Method!.CustomerToken);
            Assert.Equal(4, confirmation.Method.Last4.Length);
            Assert.False(string.IsNullOrEmpty(confirmation.Method.IssuerCountry));
        }

        Assert.Equal(payment, fake.Calls.Single().MovedMoney);
    }

    [Fact]
    public async Task GivenAConfirmationScriptedToNeedTheCustomer_WhenTheStepIsCompleted_ThenItIsReadBackComplete()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.NeedsCustomer("3ds"));
        var pending = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save), Token);
        var id = pending.Value!.ConfirmationId;

        // When
        var before = await fake.GetCardConfirmationAsync(id, Token);
        fake.CompleteCustomerStep(id, succeeded: true);
        var after = await fake.GetCardConfirmationAsync(id, Token);

        // Then
        Assert.Equal(GatewayOutcomes.NeedsCustomer, pending.Outcome);
        Assert.False(string.IsNullOrEmpty(pending.CustomerAction));
        Assert.Equal(GatewayOutcomes.NeedsCustomer, before.Outcome);
        Assert.Equal(id, before.Value!.ConfirmationId);
        Assert.Equal(GatewayOutcomes.Succeeded, after.Outcome);
        Assert.NotNull(after.Value!.Method);
        Assert.Null(after.Value.Payment);
    }

    [Fact]
    public async Task GivenAPendingPayConfirmation_WhenTheStepIsCompleted_ThenThePaymentSucceedsAndIsFoundByReference()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.NeedsCustomer("3ds"));
        var pending = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Pay), Token);

        // When
        fake.CompleteCustomerStep(pending.Value!.ConfirmationId, succeeded: true);

        // Then
        var after = await fake.GetCardConfirmationAsync(pending.Value.ConfirmationId, Token);
        Assert.Equal(GatewayPaymentStates.Succeeded, after.Value!.Payment!.State);
        Assert.Equal(GatewayPaymentStates.NeedsCustomer, pending.Value.Payment!.State);
        Assert.Equal(after.Value.Payment.PaymentId, (await fake.FindPaymentAsync("order-c", Token)).Value!.PaymentId);
    }

    [Fact]
    public async Task GivenAPendingConfirmation_WhenTheStepFails_ThenItIsReadBackDeclined()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.NeedsCustomer("3ds"));
        var pending = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Pay), Token);

        // When
        fake.CompleteCustomerStep(pending.Value!.ConfirmationId, succeeded: false);

        // Then
        var after = await fake.GetCardConfirmationAsync(pending.Value.ConfirmationId, Token);
        Assert.Equal(GatewayOutcomes.Declined, after.Outcome);
        Assert.Equal(FakePaymentGateway.CustomerStepFailedCode, after.Code);
    }

    [Fact]
    public async Task GivenAnUnknownConfirmationId_WhenItIsReadBack_ThenItIsDeclinedAsNotFound()
    {
        // When
        var result = await new FakePaymentGateway().GetCardConfirmationAsync("cc_unknown", Token);

        // Then
        Assert.Equal(FakePaymentGateway.NotFoundCode, result.Code);
    }

    [Fact]
    public void GivenAnUnknownConfirmationId_WhenItsStepIsCompleted_ThenItThrows()
    {
        // When / Then
        Assert.Throws<ArgumentException>(() => new FakePaymentGateway().CompleteCustomerStep("cc_unknown", true));
    }

    [Fact]
    public async Task GivenAChargeScriptedToActButStayUnknown_WhenItIsMade_ThenThePaymentIsHeldButTheAnswerIsUnknown()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.ScriptActedButUnknown(GatewayOperations.ChargeSavedMethod);

        // When
        var result = await fake.ChargeSavedMethodAsync(Charge(reference: "order-9"), Token);

        // Then
        Assert.Equal(GatewayOutcomes.Unavailable, result.Outcome);
        Assert.True(result.OutcomeUnknown);
        Assert.True(Assert.Single(fake.Calls).MovedMoney);
        var found = await fake.FindPaymentAsync("order-9", Token);
        Assert.Equal(GatewayPaymentStates.Succeeded, found.Value!.State);
    }

    [Theory]
    [InlineData(GatewayOperations.Refund)]
    [InlineData(GatewayOperations.StartPixPayment)]
    [InlineData(GatewayOperations.ConfirmCard)]
    [InlineData(GatewayOperations.ChargeSavedMethod)]
    public void GivenAMoneyMovingOperation_WhenItIsScriptedToActButStayUnknown_ThenItIsAccepted(
        GatewayOperations operation)
    {
        // When / Then
        new FakePaymentGateway().ScriptActedButUnknown(operation);
    }

    [Theory]
    [InlineData(GatewayOperations.CheckCredentials)]
    [InlineData(GatewayOperations.GetPayment)]
    [InlineData(GatewayOperations.ReadNotification)]
    public void GivenAnOperationThatMovesNoMoney_WhenItIsScriptedToActButStayUnknown_ThenItThrows(
        GatewayOperations operation)
    {
        // When / Then
        Assert.Throws<ArgumentException>(() => new FakePaymentGateway().ScriptActedButUnknown(operation));
    }

    [Fact]
    public async Task GivenARefundScriptedToActButStayUnknown_WhenItIsMade_ThenItAnswersUnknownAndMovedMoney()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.ScriptActedButUnknown(GatewayOperations.Refund);

        // When
        var result = await fake.RefundAsync(
            new RefundRequest { PaymentId = "pay_1", Amount = new Money(500, "BRL"), IdempotencyKey = "key-r" }, Token);

        // Then
        Assert.True(result.OutcomeUnknown);
        Assert.True(Assert.Single(fake.Calls).MovedMoney);
    }

    [Fact]
    public async Task GivenNothingScripted_WhenARefundIsMade_ThenItSucceeds()
    {
        // When
        var result = await new FakePaymentGateway().RefundAsync(
            new RefundRequest { PaymentId = "pay_1", Amount = new Money(500, "BRL"), IdempotencyKey = "key-r" }, Token);

        // Then
        Assert.Equal(GatewayRefundStates.Succeeded, result.Value!.State);
        Assert.Equal("pay_1", result.Value.PaymentId);
        Assert.False(string.IsNullOrEmpty(result.Value.RefundId));
    }

    [Fact]
    public async Task GivenNothingScripted_WhenAPixPaymentStarts_ThenItAnswersAPayloadAndTheExpiryAndHoldsItPending()
    {
        // Given
        var fake = new FakePaymentGateway();
        var request = new PixChargeRequest
        {
            Amount = new Money(1000, "BRL"),
            Reference = "order-pix",
            ExpiresAt = Now.AddHours(1),
            IdempotencyKey = "k"
        };

        // When
        var result = await fake.StartPixPaymentAsync(request, Token);

        // Then
        Assert.False(string.IsNullOrEmpty(result.Value!.QrCodePayload));
        Assert.Equal(Now.AddHours(1), result.Value.ExpiresAt);
        var payment = await fake.GetPaymentAsync(result.Value.PaymentId, Token);
        Assert.Equal(GatewayPaymentStates.Pending, payment.Value!.State);
    }

    [Fact]
    public async Task GivenAnUnknownPaymentOrReference_WhenItIsLookedUp_ThenItIsNotFoundOrNull()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var get = await fake.GetPaymentAsync("pay_unknown", Token);
        var find = await fake.FindPaymentAsync("order-unknown", Token);

        // Then
        Assert.Equal(FakePaymentGateway.NotFoundCode, get.Code);
        Assert.Equal(GatewayOutcomes.Succeeded, find.Outcome);
        Assert.Null(find.Value);
    }

    [Fact]
    public async Task GivenASavedMethod_WhenItIsRemovedTwice_ThenTheFirstRemovesItAndTheSecondFindsNone()
    {
        // Given
        var fake = new FakePaymentGateway();
        var saved = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save), Token);

        // When
        var first = await fake.RemoveSavedMethodAsync(saved.Value!.Method!.Token, Token);
        var second = await fake.RemoveSavedMethodAsync(saved.Value.Method.Token, Token);

        // Then
        Assert.True(first.Value);
        Assert.False(second.Value);
    }

    [Fact]
    public async Task GivenNothingScripted_WhenACardEntryIsPrepared_ThenItNamesTheCompanyAndAClientKey()
    {
        // When
        var result = await new FakePaymentGateway("stripe-fake").PrepareCardEntryAsync(
            new CardEntryRequest { Amount = new Money(1990, "BRL"), Mode = CardEntryModes.Pay, Reference = "o" }, Token);

        // Then
        Assert.Equal("stripe-fake", result.Value!.Company);
        Assert.False(string.IsNullOrEmpty(result.Value.ClientKey));
    }

    [Fact]
    public async Task GivenANotification_WhenTheFakeReadsItBack_ThenItIsAcceptedWithTheTypeObjectAndReference()
    {
        // Given
        var fake = new FakePaymentGateway();
        var notification = fake.Notify(GatewayEventTypes.PaymentSucceeded, "pay_1", "order-1", Now);

        // When
        var first = await fake.ReadNotificationAsync(notification, Now.AddSeconds(300), Token);
        var second = await fake.ReadNotificationAsync(notification, Now, Token);

        // Then
        Assert.Equal(NotificationOutcomes.Accepted, first.Outcome);
        Assert.Equal(GatewayEventTypes.PaymentSucceeded, first.Event!.Type);
        Assert.Equal("pay_1", first.Event.ObjectId);
        Assert.Equal("order-1", first.Event.Reference);
        Assert.Equal(Now, first.Event.OccurredAt);
        Assert.Equal(first.Event.EventId, second.Event!.EventId);
    }

    [Fact]
    public async Task GivenADisputeNotification_WhenItIsRead_ThenItNamesThePaymentAndCarriesADisputeId()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.ReadNotificationAsync(
            fake.Notify(GatewayEventTypes.DisputeOpened, "pay_1", null, Now), Now, Token);

        // Then
        Assert.Equal("pay_1", result.Event!.ObjectId);
        Assert.False(string.IsNullOrEmpty(result.Event.DisputeId));
        Assert.Null(result.Event.Reference);
        Assert.Null(result.Event.DisputeOutcome);
    }

    [Theory]
    [InlineData(GatewayDisputeOutcomes.Won)]
    [InlineData(GatewayDisputeOutcomes.Lost)]
    public async Task GivenAClosedDisputeNotification_WhenItIsRead_ThenItSaysHowTheDisputeEnded(
        GatewayDisputeOutcomes outcome)
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.ReadNotificationAsync(
            fake.Notify(GatewayEventTypes.DisputeClosed, "pay_1", null, Now, outcome), Now, Token);

        // Then
        Assert.Equal(GatewayEventTypes.DisputeClosed, result.Event!.Type);
        Assert.False(string.IsNullOrEmpty(result.Event.DisputeId));
        Assert.Equal(outcome, result.Event.DisputeOutcome);
    }

    [Fact]
    public void GivenAClosedDisputeWithoutAnOutcome_WhenNotified_ThenItThrows()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When & Then
        Assert.Throws<ArgumentException>(() => fake.Notify(GatewayEventTypes.DisputeClosed, "pay_1", null, Now));
    }

    [Fact]
    public void GivenAnotherEventWithAnOutcome_WhenNotified_ThenItThrows()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When & Then
        Assert.Throws<ArgumentException>(() =>
            fake.Notify(GatewayEventTypes.DisputeOpened, "pay_1", null, Now, GatewayDisputeOutcomes.Lost));
    }

    [Theory]
    [InlineData(301)]
    [InlineData(-301)]
    public async Task GivenANotificationSignedBeyondThreeHundredSeconds_WhenItIsRead_ThenItIsRefused(int seconds)
    {
        // Given
        var fake = new FakePaymentGateway();
        var notification = fake.Notify(GatewayEventTypes.PaymentFailed, "pay_1", "order-1", Now);

        // When
        var result = await fake.ReadNotificationAsync(notification, Now.AddSeconds(seconds), Token);

        // Then
        Assert.Equal(NotificationOutcomes.Refused, result.Outcome);
    }

    [Fact]
    public async Task GivenAnotherFakesNotification_WhenItIsRead_ThenItIsRefused()
    {
        // Given: two fakes share nothing, their secrets included
        var notification = new FakePaymentGateway().Notify(GatewayEventTypes.PaymentFailed, "pay_1", "o", Now);

        // When
        var result = await new FakePaymentGateway().ReadNotificationAsync(notification, Now, Token);

        // Then
        Assert.Equal(NotificationOutcomes.Refused, result.Outcome);
    }

    public static TheoryData<string, string> BrokenNotifications => new()
    {
        { "missing header", "" },
        { "malformed header", "nonsense" },
        { "unparseable body", "{not json" },
        { "unknown type", """{"id":"evt_1","type":"Teleported","object_id":"x","occurred_at":0}""" }
    };

    [Theory]
    [MemberData(nameof(BrokenNotifications))]
    public async Task GivenABrokenNotification_WhenItIsRead_ThenItIsRefusedOrIgnoredAndNothingThrows(string what,
        string variant)
    {
        // Given
        var fake = new FakePaymentGateway();
        var good = fake.Notify(GatewayEventTypes.PaymentFailed, "pay_1", "order-1", Now);
        var notification = what switch
        {
            "missing header" => good with { Headers = new Dictionary<string, string>() },
            "malformed header" => good with
            {
                Headers = new Dictionary<string, string> { [FakePaymentGateway.SignatureHeaderName] = variant }
            },
            _ => fake.SignedBody(variant, Now)
        };

        // When
        var result = await fake.ReadNotificationAsync(notification, Now, Token);

        // Then
        Assert.Equal(what == "unknown type" ? NotificationOutcomes.Ignored : NotificationOutcomes.Refused,
            result.Outcome);
    }

    [Fact]
    public async Task GivenANotificationWhoseHeaderNameIsInAnotherCase_WhenItIsRead_ThenItIsStillAccepted()
    {
        // Given
        var fake = new FakePaymentGateway();
        var good = fake.Notify(GatewayEventTypes.RefundSucceeded, "re_1", null, Now);
        var lower = good with
        {
            Headers = new Dictionary<string, string>
            {
                [FakePaymentGateway.SignatureHeaderName.ToLowerInvariant()] =
                    good.Headers[FakePaymentGateway.SignatureHeaderName]
            }
        };

        // When / Then
        Assert.Equal(NotificationOutcomes.Accepted, (await fake.ReadNotificationAsync(lower, Now, Token)).Outcome);
    }

    [Fact]
    public async Task GivenTwoFakes_WhenTheFirstIsScriptedAndCalled_ThenTheSecondKeepsNoneOfItsStateOrCalls()
    {
        // Given
        var first = new FakePaymentGateway("first");
        var second = new FakePaymentGateway("second");
        first.Script(GatewayOperations.ChargeSavedMethod,
            GatewayResult<GatewayPayment>.Unavailable(outcomeUnknown: false));

        // When
        var failed = await first.ChargeSavedMethodAsync(Charge(), Token);
        var fallback = await second.ChargeSavedMethodAsync(Charge(), Token);

        // Then
        Assert.False(failed.OutcomeUnknown);
        Assert.Equal(GatewayOutcomes.Succeeded, fallback.Outcome);
        Assert.Single(first.Calls);
        Assert.Single(second.Calls);
        Assert.Null((await first.FindPaymentAsync("order-1", Token)).Value);
    }

    [Fact]
    public async Task GivenAScriptedSucceededPayment_WhenItIsAnswered_ThenTheFakeHoldsItByReference()
    {
        // Given
        var fake = new FakePaymentGateway();
        var payment = new GatewayPayment
        {
            PaymentId = "pay_scripted",
            Amount = new Money(1990, "BRL"),
            State = GatewayPaymentStates.Succeeded
        };
        fake.Script(GatewayOperations.ChargeSavedMethod, GatewayResult<GatewayPayment>.Succeeded(payment));

        // When
        await fake.ChargeSavedMethodAsync(Charge(reference: "order-s"), Token);

        // Then
        Assert.Same(payment, (await fake.FindPaymentAsync("order-s", Token)).Value);
        Assert.Same(payment, (await fake.GetPaymentAsync("pay_scripted", Token)).Value);
        Assert.True(fake.Calls[0].MovedMoney);
    }

    [Fact]
    public async Task GivenAScriptedPixCharge_WhenItIsAnswered_ThenTheFakeHoldsItsPaymentPending()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.StartPixPayment, GatewayResult<PixCharge>.Succeeded(new PixCharge
        {
            PaymentId = "pay_pix",
            QrCodePayload = "payload",
            ExpiresAt = Now.AddHours(1)
        }));
        fake.Script(GatewayOperations.StartPixPayment, GatewayResult<PixCharge>.Declined("pix_unavailable"));

        // When
        var first = await fake.StartPixPaymentAsync(Pix("order-p1", "k1"), Token);
        var second = await fake.StartPixPaymentAsync(Pix("order-p2", "k2"), Token);

        // Then
        Assert.Equal("pay_pix", first.Value!.PaymentId);
        Assert.Equal(GatewayPaymentStates.Pending, (await fake.FindPaymentAsync("order-p1", Token)).Value!.State);
        Assert.Equal("pix_unavailable", second.Code);
        Assert.Null((await fake.FindPaymentAsync("order-p2", Token)).Value);
        Assert.Equal([true, false], fake.Calls.Take(2).Select(call => call.MovedMoney));
    }

    [Fact]
    public async Task GivenAScriptedCompleteConfirmation_WhenItIsAnswered_ThenTheFakeHoldsItsPaymentAndMethod()
    {
        // Given
        var fake = new FakePaymentGateway();
        var payment = new GatewayPayment
        {
            PaymentId = "pay_c",
            Amount = new Money(1990, "BRL"),
            State = GatewayPaymentStates.Succeeded
        };
        var method = new SavedMethod
        {
            Token = "pm_c",
            CustomerToken = "cus_1",
            Brand = "visa",
            Last4 = "4242",
            ExpiryMonth = 1,
            ExpiryYear = 2031
        };
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.Succeeded(
            CardConfirmation.Complete("cc_scripted", CardEntryModes.PayAndSave, payment, method)));

        // When
        await fake.ConfirmCardAsync(Confirmation(CardEntryModes.PayAndSave), Token);

        // Then
        Assert.True(fake.Calls[0].MovedMoney);
        Assert.Same(payment, (await fake.FindPaymentAsync("order-c", Token)).Value);
        Assert.Equal(GatewayOutcomes.Succeeded, (await fake.GetCardConfirmationAsync("cc_scripted", Token)).Outcome);
        Assert.True((await fake.RemoveSavedMethodAsync("pm_c", Token)).Value);
    }

    [Fact]
    public async Task GivenAScriptedCompleteSave_WhenItIsAnswered_ThenItMovesNoMoney()
    {
        // Given
        var fake = new FakePaymentGateway();
        var method = new SavedMethod
        {
            Token = "pm_s",
            CustomerToken = "cus_1",
            Brand = "visa",
            Last4 = "4242",
            ExpiryMonth = 1,
            ExpiryYear = 2031
        };
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.Succeeded(
            CardConfirmation.Complete("cc_s", CardEntryModes.Save, null, method)));
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.Declined("card_declined"));

        // When
        await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save, "k1"), Token);
        var declined = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save, "k2"), Token);

        // Then
        Assert.False(fake.Calls[0].MovedMoney);
        Assert.Equal("card_declined", declined.Code);
    }

    [Fact]
    public async Task GivenAPendingConfirmationScriptedWithItsOwnId_WhenItIsAnswered_ThenItKeepsTheIdAndAction()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.NeedsCustomer(
            "https://bank.invalid/3ds", CardConfirmation.Pending("cc_mine")));

        // When
        var pending = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save), Token);

        // Then
        Assert.Equal("cc_mine", pending.Value!.ConfirmationId);
        Assert.Equal("https://bank.invalid/3ds", pending.CustomerAction);
        Assert.Null(pending.Value.Payment);
        Assert.Equal(GatewayOutcomes.NeedsCustomer, (await fake.GetCardConfirmationAsync("cc_mine", Token)).Outcome);
    }

    [Fact]
    public async Task GivenACardSavedWithNoCustomerToken_WhenItIsConfirmed_ThenTheMethodGetsAGeneratedCustomer()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save) with { CustomerToken = null },
            Token);

        // Then
        Assert.StartsWith("cus_", result.Value!.Method!.CustomerToken);
        Assert.Equal(FakePaymentGateway.DefaultIssuerCountry, result.Value.Method.IssuerCountry);
    }

    [Fact]
    public async Task GivenACardIssuedOutsideBrazil_WhenItIsChargedInUsd_ThenItGoesThrough()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.SetIssuerCountry("pm_1", "AR");

        // When / Then
        Assert.Equal(GatewayOutcomes.Succeeded, (await fake.ChargeSavedMethodAsync(Charge(currency: "USD"), Token)).Outcome);
    }

    [Fact]
    public async Task GivenNullIdsAndTokens_WhenTheyAreLookedUp_ThenNothingIsFound()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When / Then
        Assert.Equal(FakePaymentGateway.NotFoundCode, (await fake.GetPaymentAsync(null!, Token)).Code);
        Assert.Equal(FakePaymentGateway.NotFoundCode, (await fake.GetCardConfirmationAsync(null!, Token)).Code);
        Assert.Null((await fake.FindPaymentAsync(null!, Token)).Value);
        Assert.False((await fake.RemoveSavedMethodAsync(null!, Token)).Value);
    }

    public static TheoryData<string> MalformedSignatures => new()
    {
        "t=abc,v1=00",
        "t=1768478400",
        "v1=00",
        "t=1768478400,v1=00,t=1"
    };

    [Theory]
    [MemberData(nameof(MalformedSignatures))]
    public async Task GivenAMalformedSignature_WhenItIsRead_ThenItIsRefused(string signature)
    {
        // Given
        var fake = new FakePaymentGateway();
        var notification = fake.Notify(GatewayEventTypes.PaymentFailed, "pay_1", "o", Now) with
        {
            Headers = new Dictionary<string, string> { [FakePaymentGateway.SignatureHeaderName] = signature }
        };

        // When / Then
        Assert.Equal(NotificationOutcomes.Refused, (await fake.ReadNotificationAsync(notification, Now, Token)).Outcome);
    }

    public static TheoryData<string> UnreadableBodies => new()
    {
        "[]",
        "null",
        """{"type":"PaymentFailed","object_id":"x","occurred_at":0}""",
        """{"id":"evt_1","object_id":"x","occurred_at":0}""",
        """{"id":"evt_1","type":"PaymentFailed","occurred_at":0}""",
        """{"id":"evt_1","type":"PaymentFailed","object_id":"x"}""",
        """{"id":"evt_1","type":"PaymentFailed","object_id":"x","occurred_at":"soon"}""",
        """{"id":7,"type":"PaymentFailed","object_id":"x","occurred_at":0}""",
        """{"id":"evt_1","type":"DisputeOpened","object_id":"x","occurred_at":0}""",
        """{"id":"evt_1","type":"PaymentFailed","object_id":"x","occurred_at":999999999999999}"""
    };

    [Theory]
    [MemberData(nameof(UnreadableBodies))]
    public async Task GivenAVerifiedBodyThatIsNotAnEventTheFakeCanRead_WhenItIsRead_ThenItIsRefused(string body)
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.ReadNotificationAsync(fake.SignedBody(body, Now), Now, Token);

        // Then
        Assert.Equal(NotificationOutcomes.Refused, result.Outcome);
    }

    [Fact]
    public async Task GivenANotification_WhenItIsRead_ThenTheReadIsRecordedAsReachingNoCompany()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        await fake.ReadNotificationAsync(fake.Notify(GatewayEventTypes.MethodSaved, "cc_1", null, Now), Now, Token);

        // Then
        var call = Assert.Single(fake.Calls);
        Assert.Equal(GatewayOperations.ReadNotification, call.Operation);
        Assert.False(call.ReachedCompany);
    }

    private static PixChargeRequest Pix(string reference, string key) => new()
    {
        Amount = new Money(1000, "BRL"),
        Reference = reference,
        ExpiresAt = Now.AddHours(1),
        IdempotencyKey = key
    };

    [Fact]
    public async Task GivenACardConfirmationInACurrencyTheFakeDoesNotCharge_WhenItIsMade_ThenItIsRefusedBeforeTheCompany()
    {
        // Given
        var fake = new FakePaymentGateway(currencies: ["BRL"]);

        // When
        var result = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Pay, currency: "EUR"), Token);

        // Then
        Assert.Equal(GatewayErrorCodes.CurrencyNotSupported, result.Code);
        Assert.False(Assert.Single(fake.Calls).ReachedCompany);
    }

    [Fact]
    public async Task GivenAChargeScriptedToNeedTheCustomerWithNoPayment_WhenItIsMade_ThenThePaymentIsBuiltAndHeld()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.ChargeSavedMethod, GatewayResult<GatewayPayment>.NeedsCustomer("3ds"));

        // When
        var result = await fake.ChargeSavedMethodAsync(Charge(reference: "order-n"), Token);

        // Then
        Assert.Equal(GatewayOutcomes.NeedsCustomer, result.Outcome);
        Assert.Equal(GatewayPaymentStates.NeedsCustomer, result.Value!.State);
        Assert.Equal(new Money(1990, "BRL"), result.Value.Amount);
        Assert.Same(result.Value, (await fake.FindPaymentAsync("order-n", Token)).Value);
        Assert.False(fake.Calls[0].MovedMoney);
    }

    [Fact]
    public async Task GivenPendingConfirmations_WhenEveryStepIsCompleted_ThenEachReadsBackComplete()
    {
        // Given
        var fake = new FakePaymentGateway();
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.NeedsCustomer("3ds"));
        fake.Script(GatewayOperations.ConfirmCard, GatewayResult<CardConfirmation>.NeedsCustomer("3ds"));
        var first = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save, "k1"), Token);
        var second = await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Pay, "k2"), Token);

        // When
        fake.CompletePendingSteps(succeeded: true);

        // Then
        foreach (var id in new[] { first.Value!.ConfirmationId, second.Value!.ConfirmationId })
        {
            Assert.Equal(GatewayOutcomes.Succeeded, (await fake.GetCardConfirmationAsync(id, Token)).Outcome);
        }
    }

    [Fact]
    public async Task GivenACanceledToken_WhenACallIsMade_ThenItThrowsAndRecordsNothing()
    {
        // Given
        var fake = new FakePaymentGateway();
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        // When / Then
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fake.CheckCredentialsAsync(source.Token));
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void GivenATokenAndACountry_WhenEitherIsBlank_ThenSettingTheIssuerCountryThrows()
    {
        // Given
        var fake = new FakePaymentGateway();

        // When / Then
        Assert.ThrowsAny<ArgumentException>(() => fake.SetIssuerCountry("", "BR"));
        Assert.ThrowsAny<ArgumentException>(() => fake.SetIssuerCountry("pm_1", " "));
    }

    [Fact]
    public async Task GivenASavedMethod_WhenItIsRead_ThenItAnswersTheMethodAsSaved()
    {
        // Given
        var fake = new FakePaymentGateway();
        var saved = (await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save), Token)).Value!.Method!;

        // When
        var result = await fake.GetSavedMethodAsync(saved.Token, Token);

        // Then
        Assert.Equal(GatewayOutcomes.Succeeded, result.Outcome);
        Assert.Equal(saved, result.Value);
        Assert.Equal(GatewayOperations.GetSavedMethod, fake.Calls[^1].Operation);
    }

    [Theory]
    [InlineData("pm_unknown")]
    [InlineData("")]
    public async Task GivenATokenTheFakeDoesNotHold_WhenItIsRead_ThenItIsDeclinedAsNotFound(string token)
    {
        // Given
        var fake = new FakePaymentGateway();

        // When
        var result = await fake.GetSavedMethodAsync(token, Token);

        // Then
        Assert.Equal(GatewayOutcomes.Declined, result.Outcome);
        Assert.Equal(FakePaymentGateway.NotFoundCode, result.Code);
    }

    [Fact]
    public async Task GivenARemovedMethod_WhenItIsRead_ThenItIsDeclinedAsNotFound()
    {
        // Given
        var fake = new FakePaymentGateway();
        var saved = (await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save), Token)).Value!.Method!;
        await fake.RemoveSavedMethodAsync(saved.Token, Token);

        // When
        var result = await fake.GetSavedMethodAsync(saved.Token, Token);

        // Then
        Assert.Equal(FakePaymentGateway.NotFoundCode, result.Code);
    }

    [Fact]
    public async Task GivenAMethodHeldWithNewDetails_WhenItIsRead_ThenItAnswersTheNewDetailsAndChargesByItsCountry()
    {
        // Given
        var fake = new FakePaymentGateway();
        var saved = (await fake.ConfirmCardAsync(Confirmation(CardEntryModes.Save), Token)).Value!.Method!;
        var updated = saved with { Last4 = "1881", ExpiryMonth = 3, ExpiryYear = 2031, IssuerCountry = "BR" };

        // When
        fake.HoldSavedMethod(updated);
        var result = await fake.GetSavedMethodAsync(saved.Token, Token);
        var charge = await fake.ChargeSavedMethodAsync(Charge(currency: "USD", method: saved.Token), Token);

        // Then
        Assert.Equal(updated, result.Value);
        Assert.Equal(GatewayErrorCodes.CardCurrencyMismatch, charge.Code);
    }

    [Fact]
    public async Task GivenAMethodTheFakeNeverSaved_WhenItIsHeld_ThenItCanBeReadAndRemoved()
    {
        // Given
        var fake = new FakePaymentGateway();
        var method = new SavedMethod
        {
            Token = "pm_held",
            CustomerToken = "cus_1",
            Brand = "mastercard",
            Last4 = "4444",
            ExpiryMonth = 1,
            ExpiryYear = 2030,
            IssuerCountry = "us"
        };

        // When
        fake.HoldSavedMethod(method);
        var read = await fake.GetSavedMethodAsync("pm_held", Token);
        var removed = await fake.RemoveSavedMethodAsync("pm_held", Token);

        // Then
        Assert.Equal(method with { IssuerCountry = "US" }, read.Value);
        Assert.True(removed.Value);
    }

    [Fact]
    public void GivenAMethodWithABlankTokenOrCountry_WhenItIsHeld_ThenHoldingItThrows()
    {
        // Given
        var fake = new FakePaymentGateway();
        var method = new SavedMethod
        {
            Token = "pm_1",
            CustomerToken = "cus_1",
            Brand = "visa",
            Last4 = "4242",
            ExpiryMonth = 1,
            ExpiryYear = 2030,
            IssuerCountry = "US"
        };

        // When / Then
        Assert.ThrowsAny<ArgumentException>(() => fake.HoldSavedMethod(method with { Token = " " }));
        Assert.ThrowsAny<ArgumentException>(() => fake.HoldSavedMethod(method with { IssuerCountry = "" }));
        Assert.ThrowsAny<ArgumentNullException>(() => fake.HoldSavedMethod(null!));
    }
}
