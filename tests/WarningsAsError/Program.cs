using System;
using Microsoft.AspNetCore.WebUtilities;

foreach (var (key, values) in QueryHelpers.ParseQuery("key=value1&key=value2"))
{
    foreach (var value in values)
    {
        Console.WriteLine($"{key}: {value}");
    }
}
