using ArturRios.Billing.Gateway;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ArturRios.Billing.Testing;

/// <summary>
/// The operation suite for a gateway package: every operation's results, refusals, card confirmation modes, the
/// Brazilian-card currency rule, idempotency keys, Pix, credentials, settings, logging and the factory, checked against
/// the gateway contract (core BR-30 to BR-38, BR-41, BR-44 and BR-45).
/// </summary>
/// <typeparam name="TFixture">The gateway package's fixture, created afresh for every check.</typeparam>
/// <remarks>
/// <para>
/// Derive it once per fixture in the package's test project; xUnit runs every check. A check the declaration makes
/// moot (Pix checks for a gateway that declares no Pix, the Brazilian-card check for one that does not charge in BRL
/// and another currency, the key check for one that passes no idempotency key) passes without calling the gateway, so
/// a package's test run skips nothing.
/// </para>
/// <para>
/// The kit programs the stub just before each call it makes, with the neutral answers of
/// <see cref="GatewayStubAnswer"/>, and uses tokens, keys and references made for the check alone. A read the kit makes
/// reads what the kit made first: a payment it charged, a confirmation it left waiting for the customer.
/// </para>
/// </remarks>
public abstract class PaymentGatewayConformance<TFixture> : GatewayConformanceSuite<TFixture>
    where TFixture : IPaymentGatewayFixture, new()
{
    private const string KitDeclineCode = "kit_declined";

    private static readonly CardEntryModes[] Modes =
        [CardEntryModes.Pay, CardEntryModes.PayAndSave, CardEntryModes.Save];

    private static readonly (GatewayStubAnswer Answer, string Description)[] CompanyFailures =
    [
        (GatewayStubAnswer.ServerError(), "answers a server error"),
        (GatewayStubAnswer.Timeout(), "times out"),
        (GatewayStubAnswer.NetworkFailure(), "fails at the network"),
        (GatewayStubAnswer.Undocumented(), "gives an undocumented answer")
    ];

    /// <summary>FR-GK-01: every operation answers Succeeded, with its value, when the stub succeeds (core BR-30).</summary>
    [Fact]
    public Task EveryOperationAnswersSucceededWhenTheStubSucceeds() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var operation in kit.Operations)
        {
            var answer = await kit.RunAsync(operation, GatewayStubAnswer.Succeeded());
            var (fits, expected) = SucceededValue(operation, answer, check.Capabilities.Company);
            if (answer.Outcome != GatewayOutcomes.Succeeded || !fits)
            {
                Fail(GatewayRules.Result, $"{operation} to answer Succeeded with {expected} when the stub succeeds",
                    $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-GK-02: every operation the company answers answers Declined with the stub's code when the stub declines
    /// (core BR-31).
    /// </summary>
    [Fact]
    public Task EveryOperationAnswersDeclinedWithTheStubsCode() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var operation in kit.StubbedOperations)
        {
            var answer = await kit.RunAsync(operation, GatewayStubAnswer.Declined(KitDeclineCode));
            if (answer.Outcome != GatewayOutcomes.Declined || answer.Code != KitDeclineCode)
            {
                Fail(GatewayRules.Declined, $"{operation} to answer Declined with {KitDeclineCode} when the stub declines",
                    $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-GK-03: confirming a card, in each mode, and charging a saved method answer NeedsCustomer with a customer
    /// action when the stub asks for a customer step: a pending confirmation with its id and no saved method, whose
    /// payment needs the customer when the mode pays, and a payment that needs the customer (core BR-33).
    /// </summary>
    [Fact]
    public Task CardStepsAnswerNeedsCustomerWithAnAction() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var mode in kit.HasCard ? Modes : [])
        {
            var answer = await kit.RunAsync(GatewayOperations.ConfirmCard, GatewayStubAnswer.NeedsCustomer(), mode);
            var pending = answer is
            {
                Outcome: GatewayOutcomes.NeedsCustomer, CustomerAction: { Length: > 0 },
                Value: CardConfirmation { Method: null } confirmation
            } && (mode == CardEntryModes.Save ||
                  confirmation.Payment?.State == GatewayPaymentStates.NeedsCustomer);
            if (!pending)
            {
                Fail(GatewayRules.CustomerStep,
                    $"ConfirmCard in {mode} mode to answer NeedsCustomer with a customer action and a pending confirmation{(mode == CardEntryModes.Save ? "" : " whose payment needs the customer")}",
                    $"it answered {answer}");
            }
        }

        var charge = await kit.RunAsync(GatewayOperations.ChargeSavedMethod, GatewayStubAnswer.NeedsCustomer());
        if (charge is not
            {
                Outcome: GatewayOutcomes.NeedsCustomer, CustomerAction: { Length: > 0 },
                Value: GatewayPayment { State: GatewayPaymentStates.NeedsCustomer }
            })
        {
            Fail(GatewayRules.CustomerStep,
                "ChargeSavedMethod to answer NeedsCustomer with a customer action and a payment that needs the customer",
                $"it answered {charge}");
        }
    });

    /// <summary>
    /// FR-GK-04: every operation the company answers answers Unavailable when the stub answers a server error, times
    /// out, fails at the network or gives an undocumented answer (core BR-32).
    /// </summary>
    [Fact]
    public Task EveryOperationAnswersUnavailableWhenTheCompanyFails() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var operation in kit.StubbedOperations)
        {
            foreach (var (stubAnswer, description) in CompanyFailures)
            {
                var answer = await kit.RunAsync(operation, stubAnswer);
                if (answer.Outcome != GatewayOutcomes.Unavailable)
                {
                    Fail(GatewayRules.Unavailable, $"{operation} to answer Unavailable when the stub {description}",
                        $"it answered {answer}");
                }
            }
        }
    });

    /// <summary>FR-GK-05: no operation throws, whatever the stub answers (core BR-30).</summary>
    [Fact]
    public Task NoOperationThrowsForAnyStubAnswer() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        GatewayStubAnswer[] answers =
        [
            GatewayStubAnswer.Succeeded(), GatewayStubAnswer.Declined(KitDeclineCode),
            GatewayStubAnswer.NeedsCustomer(), GatewayStubAnswer.NotFound(), .. CompanyFailures.Select(f => f.Answer)
        ];
        foreach (var operation in kit.Operations)
        {
            foreach (var answer in answers)
            {
                await kit.RunAsync(operation, answer);
            }
        }
    });

    /// <summary>
    /// FR-GK-06: confirming a card answers a confirmation id in every mode, and a payment only in Pay mode, a payment
    /// and a saved method in PayAndSave mode, and a saved method only in Save mode, the method carrying its issuing
    /// country (core BR-35).
    /// </summary>
    [Fact]
    public Task ConfirmedCardsAnswerWhatTheirModeAsked() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        if (!kit.HasCard)
        {
            return;
        }
        foreach (var mode in Modes)
        {
            var answer = await kit.RunAsync(GatewayOperations.ConfirmCard, GatewayStubAnswer.Succeeded(), mode);
            if (GatewayDriver.ModeFault(mode, answer) is { } fault)
            {
                Fail(GatewayRules.CardData,
                    $"ConfirmCard in {mode} mode to answer a confirmation with what {mode} asks for, a saved method with its issuing country included",
                    fault);
            }
        }
    });

    /// <summary>
    /// FR-GK-07: a card issued in Brazil, confirmed or charged in a declared currency other than BRL, is Declined with
    /// <c>billing.card_currency_mismatch</c> with no charge reaching the stub, and goes through in BRL (core BR-37).
    /// </summary>
    [Fact]
    public Task BrazilianCardsAreChargedInBrlOnly() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        var currencies = check.Capabilities.Currencies;
        var other = currencies.Where(code => code != GatewayDriver.PixCurrency).Order(StringComparer.Ordinal)
            .FirstOrDefault();
        if (!(other is not null && currencies.Contains(GatewayDriver.PixCurrency)))
        {
            return;
        }
        var token = check.CancellationToken;
        if (kit.HasCard)
        {
            var entry = kit.Next("entry");
            await BrazilianCardAsync(kit, GatewayOperations.ConfirmCard, entry, "confirmed", other!,
                currency => kit.Card.ConfirmCardAsync(kit.Confirmation(CardEntryModes.Pay, entry, currency), token));
        }

        var method = kit.Next("method");
        await BrazilianCardAsync(kit, GatewayOperations.ChargeSavedMethod, method, "charged", other!,
            currency => check.Gateway.ChargeSavedMethodAsync(kit.Charge(method, currency), token));
    });

    /// <summary>
    /// FR-GK-08: a request with a wrong amount for its mode, a currency outside the declaration, a missing or over-long
    /// idempotency key, a missing token, a missing or over-long reference, or a Pix amount outside BRL is Declined with
    /// the matching <c>billing.</c> code, with no call reaching the stub (core BR-31, BR-34, BR-36, BR-38 and BR-43).
    /// </summary>
    [Fact]
    public Task RefusedRequestsNeverReachTheStub() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var refusal in Refusals(kit, check))
        {
            var mark = check.Stub.Calls.Count;
            var answer = await refusal.Call();
            if (answer.Outcome != GatewayOutcomes.Declined || answer.Code != refusal.Code)
            {
                Fail(refusal.Rule, $"{refusal.Description} to be Declined with {refusal.Code}", $"it answered {answer}");
            }

            if (kit.Since(mark) is { Count: > 0 } calls)
            {
                Fail(refusal.Rule, $"{refusal.Description} to reach no stub call",
                    $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
            }
        }
    });

    /// <summary>
    /// FR-GK-09: a gateway declared to pass idempotency keys sends each request's key unchanged to the stub
    /// (core BR-34).
    /// </summary>
    [Fact]
    public Task IdempotencyKeysReachTheStubUnchanged() => CheckAsync(async check =>
    {
        if (!check.Capabilities.PassesIdempotencyKeys)
        {
            return;
        }
        var kit = new GatewayDriver(check);
        var token = check.CancellationToken;
        var calls = new List<(GatewayOperations Operation, string Key, Func<Task<GatewayAnswer>> Call)>();
        if (kit.HasCard)
        {
            foreach (var mode in Modes)
            {
                var request = kit.Confirmation(mode);
                calls.Add((GatewayOperations.ConfirmCard, request.IdempotencyKey,
                    () => kit.CallAsync(GatewayOperations.ConfirmCard, () => kit.Card.ConfirmCardAsync(request, token))));
            }
        }

        var charge = kit.Charge();
        calls.Add((GatewayOperations.ChargeSavedMethod, charge.IdempotencyKey,
            () => kit.CallAsync(GatewayOperations.ChargeSavedMethod,
                () => check.Gateway.ChargeSavedMethodAsync(charge, token))));
        var refund = kit.Refund();
        calls.Add((GatewayOperations.Refund, refund.IdempotencyKey,
            () => kit.CallAsync(GatewayOperations.Refund, () => check.Gateway.RefundAsync(refund, token))));
        if (kit.HasPix)
        {
            var pix = kit.PixCharge();
            calls.Add((GatewayOperations.StartPixPayment, pix.IdempotencyKey,
                () => kit.CallAsync(GatewayOperations.StartPixPayment, () => kit.Pix.StartPixPaymentAsync(pix, token))));
        }

        foreach (var (operation, key, call) in calls)
        {
            check.Stub.Answer(operation, GatewayStubAnswer.Succeeded());
            var mark = check.Stub.Calls.Count;
            await call();
            var seen = kit.Since(mark).Where(received => received.Operation == operation).ToList();
            if (!seen.Any(received => received.IdempotencyKey == key))
            {
                Fail(GatewayRules.IdempotencyKey, $"{operation}'s idempotency key {key} to reach the stub unchanged",
                    seen.Count == 0
                        ? $"the stub received no {operation} call"
                        : $"the stub saw {string.Join(", ", seen.Select(received => received.IdempotencyKey ?? "no key"))}");
            }
        }
    });

    /// <summary>
    /// FR-GK-10: removing a saved method answers Succeeded with true when the stub removes it, and with false when the
    /// stub does not know it (core BR-30).
    /// </summary>
    [Fact]
    public Task RemovingASavedMethodSaysWhetherItWasThere() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var (stubAnswer, removed, description) in new[]
                 {
                     (GatewayStubAnswer.Succeeded(), true, "removes it"),
                     (GatewayStubAnswer.NotFound(), false, "does not know it")
                 })
        {
            var answer = await kit.RunAsync(GatewayOperations.RemoveSavedMethod, stubAnswer);
            if (answer.Outcome != GatewayOutcomes.Succeeded || answer.Value is not bool value || value != removed)
            {
                Fail(GatewayRules.Result,
                    $"RemoveSavedMethod to answer Succeeded with {(removed ? "true" : "false")} when the stub {description}",
                    $"it answered {answer}");
            }
        }
    });

    /// <summary>
    /// FR-GK-21: reading a saved method answers Succeeded with the method the token names, its issuing country given,
    /// when the stub holds it, and Declined when the stub does not know it (core BR-30).
    /// </summary>
    [Fact]
    public Task SavedMethodsAreReadBackByToken() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        var held = kit.Next("method");
        check.Stub.Answer(GatewayOperations.GetSavedMethod, GatewayStubAnswer.Succeeded());
        var answer = await kit.CallAsync(GatewayOperations.GetSavedMethod,
            () => check.Gateway.GetSavedMethodAsync(held, check.CancellationToken));
        if (answer is not { Outcome: GatewayOutcomes.Succeeded, Value: SavedMethod method } || method.Token != held ||
            string.IsNullOrWhiteSpace(method.IssuerCountry))
        {
            Fail(GatewayRules.Result,
                "GetSavedMethod to answer Succeeded with the method it was asked for, its issuing country given, when the stub holds it",
                $"it answered {answer}");
        }

        var unknown = kit.Next("method");
        check.Stub.Answer(GatewayOperations.GetSavedMethod, GatewayStubAnswer.NotFound());
        var refused = await kit.CallAsync(GatewayOperations.GetSavedMethod,
            () => check.Gateway.GetSavedMethodAsync(unknown, check.CancellationToken));
        if (refused.Outcome != GatewayOutcomes.Declined)
        {
            Fail(GatewayRules.Result, "GetSavedMethod for a method the stub does not know to answer Declined",
                $"it answered {refused}");
        }
    });

    /// <summary>
    /// FR-GK-11: checking credentials answers Succeeded with true when the stub accepts them, and Declined when it
    /// refuses them (core BR-31).
    /// </summary>
    [Fact]
    public Task CredentialsAreCheckedAtTheCompany() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        var accepted = await kit.RunAsync(GatewayOperations.CheckCredentials, GatewayStubAnswer.Succeeded());
        if (accepted is not { Outcome: GatewayOutcomes.Succeeded, Value: true })
        {
            Fail(GatewayRules.Declined, "CheckCredentials to answer Succeeded with true when the stub accepts them",
                $"it answered {accepted}");
        }

        const string refused = "kit_credentials_refused";
        var refusal = await kit.RunAsync(GatewayOperations.CheckCredentials, GatewayStubAnswer.Declined(refused));
        if (refusal.Outcome != GatewayOutcomes.Declined || refusal.Code != refused)
        {
            Fail(GatewayRules.Declined, $"CheckCredentials to answer Declined with {refused} when the stub refuses them",
                $"it answered {refusal}");
        }
    });

    /// <summary>
    /// FR-GK-12: a gateway implementing Pix answers a Pix charge with its payment id, a non-empty payload and the
    /// expiry it asked for (core BR-38).
    /// </summary>
    [Fact]
    public Task PixChargesCarryAPayloadAndTheirExpiry() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        if (!kit.HasPix)
        {
            return;
        }
        var request = kit.PixCharge();
        check.Stub.Answer(GatewayOperations.StartPixPayment, GatewayStubAnswer.Succeeded());
        var answer = await kit.CallAsync(GatewayOperations.StartPixPayment,
            () => kit.Pix.StartPixPaymentAsync(request, check.CancellationToken));
        if (answer is not { Outcome: GatewayOutcomes.Succeeded, Value: PixCharge charge } ||
            charge.ExpiresAt != request.ExpiresAt)
        {
            Fail(GatewayRules.Pix,
                $"StartPixPayment to answer Succeeded with a payload and the expiry it asked for, {request.ExpiresAt:O}",
                $"it answered {answer}");
        }
    });

    /// <summary>FR-GK-13: the gateway implements exactly the method interfaces its declaration lists (core BR-41).</summary>
    [Fact]
    public Task TheGatewayImplementsExactlyItsDeclaredInterfaces() => CheckAsync(check =>
    {
        foreach (var methodInterface in Enum.GetValues<GatewayMethodInterfaces>())
        {
            var type = methodInterface.InterfaceType();
            var declared = check.Capabilities.MethodInterfaces.Contains(methodInterface);
            if (declared != type.IsInstanceOfType(check.Gateway))
            {
                Fail(GatewayRules.MethodInterfaces,
                    declared
                        ? $"the gateway to implement {type.Name}, as declared"
                        : $"the gateway not to implement {type.Name}, which is not declared",
                    declared ? "it does not" : "it does");
            }
        }

        return Task.CompletedTask;
    });

    /// <summary>
    /// FR-GK-14: the gateway's settings are listed and read under the kit prefix, registering makes no call to the
    /// stub, and leaving out any setting fails registration naming the setting and showing no setting's value
    /// (core BR-44).
    /// </summary>
    /// <remarks>
    /// The failure for a missing setting is its exception's message, with its inner exceptions'; a value it must not
    /// show is any of the settings' values of eight characters or more, which the fixture's sentinels are.
    /// </remarks>
    [Fact]
    public Task SettingsAreReadUnderTheKitPrefix() => CheckAsync(async check =>
    {
        if (check.Stub.Calls is { Count: > 0 } calls)
        {
            Fail(GatewayRules.Settings, "registering the gateway to make no call to the stub",
                $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
        }

        if (check.Settings.Keys.FirstOrDefault(name => !name.StartsWith(check.Prefix, StringComparison.Ordinal)) is
            { } outside)
        {
            Fail(GatewayRules.Settings, $"every setting under the kit prefix {check.Prefix}",
                $"the setting {outside} is not");
        }

        var reads = new List<string>();
        var fixture = new TFixture();
        var settings = CheckLifecycle.Copy(fixture.Settings(check.Prefix));
        var registered = await RegisterAsync(fixture, name =>
        {
            reads.Add(name);
            return settings.GetValueOrDefault(name);
        }, check.Prefix);
        if (registered is not null)
        {
            Fail(KitRules.GatewayRegistration, "a second fixture to register from the settings it gave",
                $"registering threw {registered.GetType().Name}: {registered.Message}");
        }

        if (reads.FirstOrDefault(name => !name.StartsWith(check.Prefix, StringComparison.Ordinal)) is { } read)
        {
            Fail(GatewayRules.Settings, $"every setting to be read under the kit prefix {check.Prefix}",
                $"{read} was read");
        }

        foreach (var name in settings.Keys)
        {
            var failure = await RegisterAsync(fixture,
                setting => setting == name ? null : settings.GetValueOrDefault(setting), check.Prefix);
            var text = failure is null ? null : Messages(failure);
            if (text is null || !text.Contains(name, StringComparison.Ordinal))
            {
                Fail(GatewayRules.Settings, $"registering without {name} to fail naming it",
                    text is null ? "it succeeded" : $"it failed with: {text}");
            }

            if (settings.FirstOrDefault(setting => setting.Value.Length >= 8 &&
                                                   text!.Contains(setting.Value, StringComparison.Ordinal)) is
                { Key: { } shown })
            {
                Fail(GatewayRules.Settings, $"the failure without {name} to show no setting's value",
                    $"it shows the value of {shown}");
            }
        }
    });

    /// <summary>
    /// FR-GK-15: no log line written while the gateway answers every operation, succeeding, declined and failing,
    /// carries a token, key or reference the kit used, the notification secret, a secret credential, or a setting
    /// whose name says it is a key, secret, token or password (core BR-35).
    /// </summary>
    /// <remarks>
    /// A line is read whole: its message, its arguments, its scopes and its exception. The kit sends no card number and
    /// sees no body, so a token stands in for the card details a gateway might log.
    /// </remarks>
    [Fact]
    public Task LogLinesCarryNoSecretTheKitUsed() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        foreach (var operation in kit.Operations)
        {
            await kit.RunAsync(operation, GatewayStubAnswer.Succeeded());
            await kit.RunAsync(operation, GatewayStubAnswer.Declined(KitDeclineCode));
            await kit.RunAsync(operation, GatewayStubAnswer.Timeout());
        }

        IEnumerable<(string Label, string Value)> secrets = kit.Used.Select(used => (Label: $"the {used.Kind} {used.Value}", used.Value))
            .Append(("the notification secret", check.Fixture.NotificationSecret));
        var factory = check.Services.GetService<IPaymentGatewayFactory>();
        secrets = secrets.Concat((factory?.CredentialFields ?? []).Where(field => field.IsSecret)
            .Where(field => check.Fixture.Credentials.ContainsKey(field.Name))
            .Select(field => ($"the secret credential {field.Name}", check.Fixture.Credentials[field.Name])));
        secrets = secrets.Concat(check.Settings.Where(setting => SecretName(setting.Key))
            .Select(setting => ($"the setting {setting.Key}", setting.Value)));
        var forbidden = secrets.Where(secret => !string.IsNullOrEmpty(secret.Value)).ToList();
        foreach (var line in check.Logs.Lines)
        {
            var text = string.Join("\n", new[] { line.Message, line.Exception?.ToString() }
                .Concat(line.Arguments.Select(argument => argument.Value?.ToString()))
                .Concat(line.Scopes.Select(scope => scope?.ToString())));
            if (forbidden.FirstOrDefault(secret => text.Contains(secret.Value, StringComparison.Ordinal)) is
                { Label: { } label })
            {
                Fail(GatewayRules.CardData,
                    "no log line to carry a token, key, secret or reference the kit used",
                    $"a {line.Level} line from {line.Category} carries {label}");
            }
        }
    });

    /// <summary>
    /// FR-GK-16: the package's factory names the declared company, creates from the fixture's credentials a gateway
    /// that answers the stub like the registered one, and answers Declined with <c>billing.credentials_invalid</c>,
    /// naming the field and showing no credential's value, with no call to the stub, for each field left out or
    /// emptied (core BR-45).
    /// </summary>
    [Fact]
    public Task TheFactoryCreatesGatewaysFromCredentials() => CheckAsync(async check =>
    {
        var factory = check.Services.GetService<IPaymentGatewayFactory>();
        if (factory is null)
        {
            Fail(GatewayRules.Factory, "the fixture to register the package's IPaymentGatewayFactory",
                "it registered none");
        }

        if (factory!.Company != check.Capabilities.Company)
        {
            Fail(GatewayRules.Factory, $"the factory to name the declared company {check.Capabilities.Company}",
                $"it names {factory.Company}");
        }

        var credentials = check.Fixture.Credentials;
        var created = Create(factory, credentials);
        var gateway = created is { Outcome: GatewayOutcomes.Succeeded, Value: { } made }
            ? made
            : throw CheckLifecycle.Failure(GatewayRules.Factory,
                "the factory to create a gateway from the fixture's credentials",
                $"it answered {GatewayAnswer.Of(created)}");

        var kit = new GatewayDriver(check);
        foreach (var (stubAnswer, expected) in new[]
                 {
                     (GatewayStubAnswer.Succeeded(), GatewayOutcomes.Succeeded),
                     (GatewayStubAnswer.Declined(KitDeclineCode), GatewayOutcomes.Declined)
                 })
        {
            var mark = check.Stub.Calls.Count;
            check.Stub.Answer(GatewayOperations.CheckCredentials, stubAnswer);
            var answer = await kit.CallAsync(GatewayOperations.CheckCredentials,
                () => gateway.CheckCredentialsAsync(check.CancellationToken));
            if (answer.Outcome != expected || kit.Since(mark).Count == 0)
            {
                Fail(GatewayRules.Factory,
                    $"the created gateway to answer the stub like the registered one, {expected} when the stub answers {stubAnswer.Kind}",
                    kit.Since(mark).Count == 0 ? "its call never reached the stub" : $"it answered {answer}");
            }
        }

        var values = credentials.Values.Where(value => value.Length > 0).ToList();
        foreach (var field in factory.CredentialFields)
        {
            foreach (var (variant, without) in new[]
                     {
                         ("left out", credentials.Where(pair => pair.Key != field.Name)),
                         ("emptied", credentials.Select(pair => pair.Key == field.Name ? new(pair.Key, "") : pair)
                             .Append(new(field.Name, "")).DistinctBy(pair => pair.Key))
                     })
            {
                var mark = check.Stub.Calls.Count;
                var refused = Create(factory, without.ToDictionary(StringComparer.Ordinal));
                var expected =
                    $"the factory, with {field.Name} {variant}, to answer Declined with {GatewayErrorCodes.CredentialsInvalid} naming {field.Name}";
                if (refused.Outcome != GatewayOutcomes.Declined ||
                    refused.Code != GatewayErrorCodes.CredentialsInvalid ||
                    refused.Message?.Contains(field.Name, StringComparison.Ordinal) != true)
                {
                    Fail(GatewayRules.Factory, expected, $"it answered {GatewayAnswer.Of(refused)}: {refused.Message}");
                }

                if (values.Any(value => refused.Message!.Contains(value, StringComparison.Ordinal)))
                {
                    Fail(GatewayRules.Factory, expected + " and showing no credential's value",
                        "its message shows a credential's value");
                }

                if (kit.Since(mark) is { Count: > 0 } calls)
                {
                    Fail(GatewayRules.Factory, expected + " with no call to the stub",
                        $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
                }
            }
        }
    });

    /// <summary>
    /// FR-GK-17: confirming a card (paying or saving it), charging a saved method, refunding and starting a Pix
    /// payment answer Unavailable with <c>OutcomeUnknown</c> true when the stub times out or answers a server error
    /// after receiving the request (core BR-32).
    /// </summary>
    [Fact]
    public Task MoneyMovingFailuresLeaveTheOutcomeUnknown() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        var calls = new List<(GatewayOperations Operation, CardEntryModes Mode)>();
        if (kit.HasCard)
        {
            calls.Add((GatewayOperations.ConfirmCard, CardEntryModes.Pay));
            calls.Add((GatewayOperations.ConfirmCard, CardEntryModes.Save));
        }

        calls.Add((GatewayOperations.ChargeSavedMethod, CardEntryModes.Pay));
        calls.Add((GatewayOperations.Refund, CardEntryModes.Pay));
        if (kit.HasPix)
        {
            calls.Add((GatewayOperations.StartPixPayment, CardEntryModes.Pay));
        }

        foreach (var (operation, mode) in calls)
        {
            foreach (var (stubAnswer, description) in CompanyFailures.Take(2))
            {
                var answer = await kit.RunAsync(operation, stubAnswer, mode);
                if (answer is not { Outcome: GatewayOutcomes.Unavailable, OutcomeUnknown: true })
                {
                    var call = operation == GatewayOperations.ConfirmCard ? $"{operation} in {mode} mode" : $"{operation}";
                    Fail(GatewayRules.Unavailable,
                        $"{call} to answer Unavailable with OutcomeUnknown true when the stub {description} after receiving it",
                        $"it answered {answer}");
                }
            }
        }
    });

    /// <summary>
    /// FR-GK-18: a pending confirmation, read back by its id, answers NeedsCustomer while its customer step is open,
    /// the complete confirmation for its mode once the stub completes the step, Declined with the stub's code when the
    /// step fails, and Declined when the stub does not know the id (core BR-33).
    /// </summary>
    [Fact]
    public Task PendingConfirmationsAreReadBackById() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        if (!kit.HasCard)
        {
            return;
        }
        foreach (var mode in Modes)
        {
            var id = await kit.PendingAsync(mode);
            var open = await ReadBackAsync(kit, check, id, GatewayStubAnswer.NeedsCustomer());
            if (open.Outcome != GatewayOutcomes.NeedsCustomer)
            {
                Fail(GatewayRules.CustomerStep,
                    $"a {mode} confirmation read back while its customer step is open to answer NeedsCustomer",
                    $"it answered {open}");
            }

            var done = await ReadBackAsync(kit, check, id, GatewayStubAnswer.Succeeded());
            if (GatewayDriver.ModeFault(mode, done) is { } fault)
            {
                Fail(GatewayRules.CustomerStep,
                    $"a {mode} confirmation read back after its customer step to answer the complete confirmation for {mode}",
                    fault);
            }
        }

        const string failed = "kit_authentication_failed";
        var failedId = await kit.PendingAsync(CardEntryModes.Pay);
        var declined = await ReadBackAsync(kit, check, failedId, GatewayStubAnswer.Declined(failed));
        if (declined.Outcome != GatewayOutcomes.Declined || declined.Code != failed)
        {
            Fail(GatewayRules.CustomerStep,
                $"a confirmation whose customer step failed to read back Declined with {failed}",
                $"it answered {declined}");
        }

        var unknown = await ReadBackAsync(kit, check, kit.Next("confirmation"), GatewayStubAnswer.NotFound());
        if (unknown.Outcome != GatewayOutcomes.Declined || string.IsNullOrWhiteSpace(unknown.Code))
        {
            Fail(GatewayRules.CustomerStep, "a confirmation id the stub does not know to read back Declined with a code",
                $"it answered {unknown}");
        }
    });

    /// <summary>
    /// FR-GK-19: a payment the kit charged is found by its reference, and a reference the stub does not hold answers
    /// Succeeded with no payment (core BR-34).
    /// </summary>
    [Fact]
    public Task PaymentsAreFoundByReference() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        var (paymentId, reference) = await kit.ChargedAsync();
        check.Stub.Answer(GatewayOperations.FindPayment, GatewayStubAnswer.Succeeded());
        var found = await kit.CallAsync(GatewayOperations.FindPayment,
            () => check.Gateway.FindPaymentAsync(reference, check.CancellationToken));
        if (found is not { Outcome: GatewayOutcomes.Succeeded, Value: GatewayPayment payment } ||
            payment.PaymentId != paymentId)
        {
            Fail(GatewayRules.IdempotencyKey, $"the payment {paymentId}, charged under {reference}, to be found by it",
                $"it answered {found}");
        }

        check.Stub.Answer(GatewayOperations.FindPayment, GatewayStubAnswer.NotFound());
        var unknown = kit.Next("reference");
        var missing = await kit.CallAsync(GatewayOperations.FindPayment,
            () => check.Gateway.FindPaymentAsync(unknown, check.CancellationToken));
        if (missing is not { Outcome: GatewayOutcomes.Succeeded, Value: null })
        {
            Fail(GatewayRules.IdempotencyKey, "a reference the stub does not hold to answer Succeeded with no payment",
                $"it answered {missing}");
        }
    });

    /// <summary>
    /// FR-GK-20: a gateway declared to prepare card entry without calling the company answers Succeeded with a card
    /// entry for its company, with no call to the stub, whatever the stub was programmed to answer (kit BR-24).
    /// </summary>
    [Fact]
    public Task CardEntryPreparedLocallyNeverReachesTheStub() => CheckAsync(async check =>
    {
        var kit = new GatewayDriver(check);
        if (!kit.HasCard || !check.Capabilities.PreparesCardEntryLocally)
        {
            return;
        }

        GatewayStubAnswer[] answers =
        [
            GatewayStubAnswer.Succeeded(), GatewayStubAnswer.Declined(KitDeclineCode), GatewayStubAnswer.NeedsCustomer(),
            GatewayStubAnswer.NotFound(), .. CompanyFailures.Select(failure => failure.Answer)
        ];
        foreach (var stubAnswer in answers)
        {
            var mark = check.Stub.Calls.Count;
            var answer = await kit.RunAsync(GatewayOperations.PrepareCardEntry, stubAnswer);
            var expected =
                $"PrepareCardEntry, declared to prepare card entry without calling the company, to answer Succeeded with a card entry for {check.Capabilities.Company} and reach no stub call when the stub is programmed with {stubAnswer.Kind}";
            if (kit.Since(mark) is { Count: > 0 } calls)
            {
                Fail(KitRules.GatewayDeclaration, expected,
                    $"the stub received {string.Join(", ", calls.Select(call => call.Operation))}");
            }

            if (answer is not { Outcome: GatewayOutcomes.Succeeded, Value: CardEntry entry } ||
                entry.Company != check.Capabilities.Company)
            {
                Fail(KitRules.GatewayDeclaration, expected, $"it answered {answer}");
            }
        }
    });

    private static (bool Fits, string Expected) SucceededValue(GatewayOperations operation, GatewayAnswer answer,
        string company) => operation switch
        {
            GatewayOperations.CheckCredentials or GatewayOperations.RemoveSavedMethod => (answer.Value is true, "true"),
            GatewayOperations.PrepareCardEntry => (answer.Value is CardEntry entry && entry.Company == company,
                $"a card entry for {company}"),
            GatewayOperations.ConfirmCard or GatewayOperations.GetCardConfirmation =>
                (answer.Value is CardConfirmation { Payment: not null }, "a complete confirmation with its payment"),
            GatewayOperations.StartPixPayment => (answer.Value is PixCharge, "a Pix charge"),
            GatewayOperations.Refund => (answer.Value is GatewayRefund, "a refund"),
            GatewayOperations.GetSavedMethod => (answer.Value is SavedMethod, "a saved method"),
            _ => (answer.Value is GatewayPayment { State: GatewayPaymentStates.Succeeded }, "a succeeded payment")
        };

    private static async Task BrazilianCardAsync<T>(GatewayDriver kit, GatewayOperations operation, string token,
        string verb, string other, Func<string, Task<GatewayResult<T>>> call)
    {
        kit.Stub.SetIssuerCountry(token, "BR");
        var mark = kit.Stub.Calls.Count;
        var refused = await kit.CallAsync(operation, () => call(other));
        var expected =
            $"a card issued in Brazil, {verb} in {other}, to be Declined with {GatewayErrorCodes.CardCurrencyMismatch}";
        if (kit.Since(mark).Any(received => received.MovedMoney))
        {
            Fail(GatewayRules.BrazilianCard, $"{expected} and no charge to reach the stub", "the stub was charged");
        }

        if (refused.Outcome != GatewayOutcomes.Declined || refused.Code != GatewayErrorCodes.CardCurrencyMismatch)
        {
            Fail(GatewayRules.BrazilianCard, expected, $"it answered {refused}");
        }

        kit.Stub.Answer(operation, GatewayStubAnswer.Succeeded());
        var accepted = await kit.CallAsync(operation, () => call(GatewayDriver.PixCurrency));
        if (accepted.Outcome != GatewayOutcomes.Succeeded)
        {
            Fail(GatewayRules.BrazilianCard, $"the same card {verb} in BRL to go through", $"it answered {accepted}");
        }
    }

    private static IEnumerable<Refusal> Refusals(GatewayDriver kit, GatewayCheckContext check)
    {
        var token = check.CancellationToken;
        var gateway = check.Gateway;
        var none = new Money(0, kit.HomeCurrency);
        var unsupported = kit.Amount(kit.Unsupported);
        var longKey = new string('k', IdempotencyKeys.MaxLength + 1);
        var longReference = new string('r', GatewayRequestValidator.MaxReferenceLength + 1);
        var refusals = new List<Refusal>();

        void Add<T>(string description, string rule, string code, GatewayOperations operation,
            Func<Task<GatewayResult<T>>> call) =>
            refusals.Add(new Refusal(description, rule, code, () => kit.CallAsync(operation, call)));

        if (kit.HasCard)
        {
            void Confirm(string description, string rule, string code, CardConfirmationRequest request) =>
                Add(description, rule, code, GatewayOperations.ConfirmCard, () => kit.Card.ConfirmCardAsync(request, token));

            Add("a card entry in Pay mode for no amount", GatewayRules.Amount, GatewayErrorCodes.AmountInvalid,
                GatewayOperations.PrepareCardEntry,
                () => kit.Card.PrepareCardEntryAsync(kit.Entry() with { Amount = none }, token));
            Confirm("a card confirmed in Pay mode for no amount", GatewayRules.Amount, GatewayErrorCodes.AmountInvalid,
                kit.Confirmation(CardEntryModes.Pay) with { Amount = none });
            Confirm("a card saved with an amount", GatewayRules.Amount, GatewayErrorCodes.AmountInvalid,
                kit.Confirmation(CardEntryModes.Save) with { Amount = kit.Amount() });
            Confirm($"a card confirmed in {kit.Unsupported}, which is not declared", GatewayRules.Currencies,
                GatewayErrorCodes.CurrencyNotSupported, kit.Confirmation(CardEntryModes.Pay) with { Amount = unsupported });
            Confirm("a card confirmed with no entry token", GatewayRules.Declined, GatewayErrorCodes.TokenMissing,
                kit.Confirmation(CardEntryModes.Pay) with { EntryToken = "" });
            Confirm("a card confirmed with no idempotency key", GatewayRules.IdempotencyKey,
                GatewayErrorCodes.IdempotencyKeyMissing, kit.Confirmation(CardEntryModes.Pay) with { IdempotencyKey = "" });
            Confirm("a card confirmed with an over-long idempotency key", GatewayRules.IdempotencyKey,
                GatewayErrorCodes.IdempotencyKeyTooLong,
                kit.Confirmation(CardEntryModes.Pay) with { IdempotencyKey = longKey });
            Confirm("a card confirmed with no reference", GatewayRules.Declined, GatewayErrorCodes.ReferenceMissing,
                kit.Confirmation(CardEntryModes.Pay) with { Reference = "" });
            Confirm("a card confirmed with an over-long reference", GatewayRules.Declined,
                GatewayErrorCodes.ReferenceTooLong, kit.Confirmation(CardEntryModes.Pay) with { Reference = longReference });
        }

        void Charge(string description, string rule, string code, SavedMethodCharge request) =>
            Add(description, rule, code, GatewayOperations.ChargeSavedMethod,
                () => gateway.ChargeSavedMethodAsync(request, token));

        Charge("a saved method charged no amount", GatewayRules.Amount, GatewayErrorCodes.AmountInvalid,
            kit.Charge() with { Amount = none });
        Charge($"a saved method charged in {kit.Unsupported}, which is not declared", GatewayRules.Currencies,
            GatewayErrorCodes.CurrencyNotSupported, kit.Charge() with { Amount = unsupported });
        Charge("a charge with no method token", GatewayRules.Declined, GatewayErrorCodes.TokenMissing,
            kit.Charge() with { MethodToken = "" });
        Charge("a charge with no customer token", GatewayRules.Declined, GatewayErrorCodes.TokenMissing,
            kit.Charge() with { CustomerToken = "" });
        Charge("a charge with no idempotency key", GatewayRules.IdempotencyKey, GatewayErrorCodes.IdempotencyKeyMissing,
            kit.Charge() with { IdempotencyKey = "" });
        Charge("a charge with an over-long idempotency key", GatewayRules.IdempotencyKey,
            GatewayErrorCodes.IdempotencyKeyTooLong, kit.Charge() with { IdempotencyKey = longKey });
        Charge("a charge with no reference", GatewayRules.Declined, GatewayErrorCodes.ReferenceMissing,
            kit.Charge() with { Reference = "" });
        Charge("a charge with an over-long reference", GatewayRules.Declined, GatewayErrorCodes.ReferenceTooLong,
            kit.Charge() with { Reference = longReference });

        void Refund(string description, string rule, string code, RefundRequest request) =>
            Add(description, rule, code, GatewayOperations.Refund, () => gateway.RefundAsync(request, token));

        Refund("a refund of no payment", GatewayRules.Declined, GatewayErrorCodes.TokenMissing,
            kit.Refund() with { PaymentId = "" });
        Refund("a refund of no amount", GatewayRules.Amount, GatewayErrorCodes.AmountInvalid,
            kit.Refund() with { Amount = none });
        Refund($"a refund in {kit.Unsupported}, which is not declared", GatewayRules.Currencies,
            GatewayErrorCodes.CurrencyNotSupported, kit.Refund() with { Amount = unsupported });
        Refund("a refund with no idempotency key", GatewayRules.IdempotencyKey, GatewayErrorCodes.IdempotencyKeyMissing,
            kit.Refund() with { IdempotencyKey = "" });

        if (kit.HasPix)
        {
            void Pix(string description, string rule, string code, PixChargeRequest request) =>
                Add(description, rule, code, GatewayOperations.StartPixPayment,
                    () => kit.Pix.StartPixPaymentAsync(request, token));

            Pix("a Pix charge of no amount", GatewayRules.Amount, GatewayErrorCodes.AmountInvalid,
                kit.PixCharge() with { Amount = new Money(0, GatewayDriver.PixCurrency) });
            Pix("a Pix charge in USD", GatewayRules.Pix, GatewayErrorCodes.PixCurrencyInvalid,
                kit.PixCharge() with { Amount = new Money(GatewayDriver.KitAmount, "USD") });
            Pix("a Pix charge with no idempotency key", GatewayRules.IdempotencyKey,
                GatewayErrorCodes.IdempotencyKeyMissing, kit.PixCharge() with { IdempotencyKey = "" });
            Pix("a Pix charge with no reference", GatewayRules.Declined, GatewayErrorCodes.ReferenceMissing,
                kit.PixCharge() with { Reference = "" });
        }

        return refusals;
    }

    private static async Task<GatewayAnswer> ReadBackAsync(GatewayDriver kit, GatewayCheckContext check, string id,
        GatewayStubAnswer stubAnswer)
    {
        check.Stub.Answer(GatewayOperations.GetCardConfirmation, stubAnswer);
        return await kit.CallAsync(GatewayOperations.GetCardConfirmation,
            () => kit.Card.GetCardConfirmationAsync(id, check.CancellationToken));
    }

    private static GatewayResult<IPaymentGateway> Create(IPaymentGatewayFactory factory,
        IReadOnlyDictionary<string, string> credentials)
    {
        try
        {
            return factory.Create(credentials);
        }
        catch (Exception exception)
        {
            throw CheckLifecycle.Failure(GatewayRules.Factory, "the factory to answer a gateway result",
                $"it threw {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static async Task<Exception?> RegisterAsync(IPaymentGatewayFixture fixture, Func<string, string?> read,
        string prefix)
    {
        var lifecycle = new CheckLifecycle();
        try
        {
            var services = lifecycle.Services();
            fixture.Register(services, read, prefix);
            await using var provider = services.BuildServiceProvider();
            provider.GetService<IPaymentGateway>();
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private static string Messages(Exception exception)
    {
        var messages = new List<string>();
        for (var current = exception; current is not null; current = current.InnerException)
        {
            messages.Add(current.Message);
        }

        return string.Join(" ", messages);
    }

    private static bool SecretName(string name) =>
        new[] { "SECRET", "KEY", "TOKEN", "PASSWORD" }.Any(word =>
            name.Contains(word, StringComparison.OrdinalIgnoreCase));

    private sealed record Refusal(string Description, string Rule, string Code, Func<Task<GatewayAnswer>> Call);
}
