Async Behavior Question
=========================


# Question 

Observe two different versions of a C# async method, below.

If I were to use the void return method, is it possible that call stack execution would continue on past the method while the query command is still executing? If continuing-past-while-executing is a possibility and I don't want this to occur then must I use the return int version? Must I use it in a certain way? Is `await UpsertProcessConfigValue(name, val);` sufficient to actually wait? Is `_ = await UpsertProcessConfigValue(name, val);` sufficient to actually wait? Or to wait, must I actually make subsequent code rely on the return value e.g. `int rowsAffected = await UpsertProcessConfigValue(name, val); if (rowsAffected > -1) DoMoreWork();`

Do both method versions free the thread to handle GUI events or just the int-returning awaitable method?


## Awaitable version with int return

``` c#
async Task<int> UpsertProcessConfigValue(string attributeName, string attributeValue)
{
    using SqlConnection connection = new(_connectionString);
    await connection.OpenAsync();
    await using SqlCommand command = new(UpsertProcessConfigValSql, connection);
    command.Parameters.AddWithValue("@AttributeName", attributeName);
    command.Parameters.AddWithValue("@AttributeValue", attributeValue);
    var rowsAffected = await command.ExecuteNonQueryAsync();
    return rowsAffected;
}
```

## Non-awaitable version with void return

``` c#
async void UpsertProcessConfigValue(string attributeName, string attributeValue)
{
    using SqlConnection connection = new(_connectionString);
    await connection.OpenAsync();
    await using SqlCommand command = new(UpsertProcessConfigValSql, connection);
    command.Parameters.AddWithValue("@AttributeName", attributeName);
    command.Parameters.AddWithValue("@AttributeValue", attributeValue);
    await command.ExecuteNonQueryAsync();
}
```


# Copilot Answer

The short answer is: `Task<int>` and `Task` behave the same with respect to awaiting and asynchronous execution. The return value is irrelevant to whether the caller waits.

The important distinction is not:
- `Task<int>` vs `void`

It's:
- `Task/Task<T>` vs `async void`


## What happens with async void?

Given:

``` c#
async void UpsertProcessConfigValue(...)
{
    await connection.OpenAsync();
    await command.ExecuteNonQueryAsync();
}
```

and called as:

``` csharp
UpsertProcessConfigValue(name, val);

// This runs immediately afterward
DoMoreWork();
```

Yes, execution continues immediately. The caller has no way to know when the database operation finishes.

Conceptually:

``` 
Call UpsertProcessConfigValue()
    Starts async work
    Returns immediately

DoMoreWork()   <-- executes while SQL may still be running
```

This is why async void is generally reserved for UI event handlers only.


## What happens with Task<int>?

Given:

``` csharp
async Task<int> UpsertProcessConfigValue(...)
{
    ...
    return rowsAffected;
}
```

If you call:

``` csharp
await UpsertProcessConfigValue(name, val);

DoMoreWork();
```

then `DoMoreWork()` will not execute until:

1. `OpenAsync()` completes
2. `ExecuteNonQueryAsync()` completes
3. The method returns

The number of affected rows is irrelevant.


## Is this enough?

Yes:

``` c#
await UpsertProcessConfigValue(name, val);
```


This fully waits for completion.

The compiler essentially treats it like:

``` c#
Task<int> task = UpsertProcessConfigValue(name, val);
await task;
```

The returned int is discarded.


## Is this enough?

Also yes:

``` c#
_ = await UpsertProcessConfigValue(name, val);
```

This waits exactly the same amount of time.

The only difference is that you're explicitly discarding the result.

Equivalent to:

``` c#
int temp = await UpsertProcessConfigValue(name, val);
```

followed immediately by ignoring temp.


## Must the return value be used?

No.

This:

``` c#
await UpsertProcessConfigValue(name, val);
DoMoreWork();
```

waits.

This:

``` c#
_ = await UpsertProcessConfigValue(name, val);
DoMoreWork();
```

also waits.

This:

``` c#
int rowsAffected = await UpsertProcessConfigValue(name, val);
DoMoreWork();
```

also waits.

The waiting behavior comes from await, not from using the returned value.


## What if I forget the await?

This is a common mistake:

``` c#
UpsertProcessConfigValue(name, val);

DoMoreWork();
```

or

``` c#
Task<int> task = UpsertProcessConfigValue(name, val);

DoMoreWork();
```

Now the SQL operation runs concurrently, and `DoMoreWork()` executes immediately.

Only later will the database operation finish.


## GUI responsiveness

Both of these methods free up the UI thread while waiting:

``` c#
async Task<int> ...
```

and

``` c#
async void ...
```

During:

``` c#
await connection.OpenAsync();
await command.ExecuteNonQueryAsync();
```

the UI thread is not blocked. Windows Forms can continue processing paint messages, mouse input, keyboard input, etc.

The difference is not UI responsiveness.

The difference is the caller's ability to coordinate with completion.


## Task / Task<T>

``` c#
await UpsertProcessConfigValue(...);

// Guaranteed completed here
```

Caller can:

- wait
- compose with other tasks
- catch exceptions normally
- cancel
- use WhenAll
- use WhenAny


## async void

``` c#
UpsertProcessConfigValue(...);
```

Caller cannot:

- wait
- know when it finished
- easily catch exceptions
- compose with other tasks


## Recommended signature

Unless this is literally a WinForms/WPF event handler:

``` c#
async void Button_Click(...)
```

your method should be one of:

``` c#
async Task UpsertProcessConfigValue(...)
```

or

``` c#
async Task<int> UpsertProcessConfigValue(...)
```

If you don't need the affected-row count, I'd simplify do:

``` c#
async Task UpsertProcessConfigValue(string attributeName, string attributeValue)
{
    using SqlConnection connection = new(_connectionString);

    await connection.OpenAsync();

    await using SqlCommand command =
        new(UpsertProcessConfigValSql, connection);

    command.Parameters.AddWithValue("@AttributeName", attributeName);
    command.Parameters.AddWithValue("@AttributeValue", attributeValue);

    await command.ExecuteNonQueryAsync();
}
```

and call it as:

``` c#
await UpsertProcessConfigValue(name, val);

// Safe to continue
DoMoreWork();
```

That gives you the asynchronous behavior, keeps the UI responsive, and guarantees the SQL operation has completed before the next line executes.
