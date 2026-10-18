
# Resultado dos testes - Backend
### Run Summary

<p>
<strong>Overall Result:</strong> ✔️ Pass <br />
<strong>Pass Rate:</strong> 100% <br />
<strong>Run Duration:</strong> 654ms <br />
<strong>Date:</strong> 2026-10-17 04:56:41 - 2026-10-17 04:56:42 <br />
<strong>Framework:</strong> .NETCoreApp,Version=v10.0 <br />
<strong>Total Tests:</strong> 14 <br />
</p>

<table>
<thead>
<tr>
<th>✔️ Passed</th>
<th>❌ Failed</th>
<th>⚠️ Skipped</th>
</tr>
</thead>
<tbody>
<tr>
<td>14</td>
<td>0</td>
<td>0</td>
</tr>
<tr>
<td>100%</td>
<td>0%</td>
<td>0%</td>
</tr>
</tbody>
</table>

### Result Sets
#### Kronyx.Tests.dll - 100%
<details>
<summary>Full Results</summary>
<table>
<thead>
<tr>
<th>Result</th>
<th>Test</th>
<th>Duration</th>
</tr>
</thead>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Domain.CustomerTests.Create_WithInvalidData_Throws(name: "Maria", email: "")</td>
<td>1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Application.CustomerServiceTests.Create_DuplicateEmail_ThrowsConflict</td>
<td>2ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Domain.CustomerTests.Create_WithInvalidData_Throws(name: "  ", email: "a@b.com")</td>
<td>< 1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Domain.CustomerTests.Create_WithInvalidData_Throws(name: "Maria", email: "sem-arroba")</td>
<td>< 1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Domain.CustomerTests.Create_WithInvalidData_Throws(name: "", email: "a@b.com")</td>
<td>< 1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Application.CustomerServiceTests.Update_ChangesData</td>
<td>< 1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Domain.CustomerTests.Create_WithValidData_NormalizesValues</td>
<td>1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Application.CustomerServiceTests.Delete_RemovesCustomer</td>
<td>2ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Application.CustomerServiceTests.Create_PersistsCustomer</td>
<td>< 1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Application.CustomerServiceTests.Get_Unknown_ThrowsNotFound</td>
<td>< 1ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Api.CustomersApiTests.Health_ReturnsOk</td>
<td>109ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Api.CustomersApiTests.Create_InvalidEmail_ReturnsBadRequest</td>
<td>45ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Api.CustomersApiTests.Create_DuplicateEmail_ReturnsConflict</td>
<td>197ms</td>
</tr>
<tr>
<td> ✔️ Passed </td>
<td>Kronyx.Tests.Api.CustomersApiTests.Crud_FullFlow</td>
<td>22ms</td>
</tr>
</tbody>
</table>
</details>

### Run Messages
<details>
<summary>Informational</summary>
<pre><code>
[xUnit.net 00:00:00.00] xUnit.net VSTest Adapter v3.1.4+50e68bbb8b (64-bit .NET 10.0.13)
[xUnit.net 00:00:00.02]   Discovering: Kronyx.Tests
[xUnit.net 00:00:00.04]   Discovered:  Kronyx.Tests
[xUnit.net 00:00:00.06]   Starting:    Kronyx.Tests
info: Microsoft.Hosting.Lifetime[14]
      Now listening on: http://*:8080
info: Microsoft.Hosting.Lifetime[0]
      Application started. Press Ctrl+C to shut down.
info: Microsoft.Hosting.Lifetime[0]
      Hosting environment: Testing
info: Microsoft.Hosting.Lifetime[0]
      Content root path: /src/src/Kronyx.Api
info: Microsoft.EntityFrameworkCore.Update[30100]
      Saved 1 entities to in-memory store.
info: Microsoft.EntityFrameworkCore.Update[30100]
      Saved 1 entities to in-memory store.
info: Microsoft.EntityFrameworkCore.Update[30100]
      Saved 1 entities to in-memory store.
info: Microsoft.EntityFrameworkCore.Update[30100]
      Saved 1 entities to in-memory store.
info: Microsoft.Hosting.Lifetime[0]
      Application is shutting down...
[xUnit.net 00:00:00.46]   Finished:    Kronyx.Tests
</code></pre>
</details>

<details>
<summary>Warning</summary>
<pre><code>
</code></pre>
</details>

<details>
<summary>Error</summary>
<pre><code>
</code></pre>
</details>



----

[Created using Liquid Test Reports](https://github.com/kurtmkurtm/LiquidTestReports)