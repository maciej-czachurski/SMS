# SMS
Share Management System

This repository now contains a minimal Blazor-based Share Management System prototype for Windows share administration:

- **Admin** configures authentication (Local AD or Entra ID), AD OU naming, repositories, users, groups, and shares.
- **Owners** can approve pending requests or directly assign users to their shares.
- **Users** can request access to the available shares.
- Creating a share automatically derives the target folder path and the dedicated **Read** / **ReadWrite** AD group names from configurable prefixes and suffixes.

## Run

```bash
dotnet run --project /tmp/workspace/maciej-czachurski/SMS/src/Sms.Web/Sms.Web.csproj
```

## Test

```bash
dotnet test /tmp/workspace/maciej-czachurski/SMS/tests/Sms.Web.Tests/Sms.Web.Tests.csproj
```
