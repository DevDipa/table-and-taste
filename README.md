# table-and-taste
In-house Restaurant Management System | BCA Final Semester Group Project

## Scan & order on a LAN

The default `http`/`https` launch profiles bind to `localhost`, so QR codes generated from them point at `http://localhost:5228`, which a phone resolves to itself. Use the `lan` profile and set a LAN-reachable base URL for QR codes:

1. Find this PC's LAN IPv4 address with `ipconfig` (for example `192.168.1.50`).
2. From `src/TableAndTaste.Web`, run:
   `dotnet user-secrets set "Qr:PublicBaseUrl" "http://192.168.1.50:5228"`
3. Start the app with `dotnet run --launch-profile lan`. This binds `http://0.0.0.0:5228`.
4. Allow inbound TCP port 5228 on Private networks in Windows Firewall.
5. Sign in, open **Dining floor**, choose **Regenerate all QR**, and print the new cards.
6. Guests must be on the same Wi-Fi/subnet; scanning a card opens the menu and ordering page.

`Qr:PublicBaseUrl` can also be supplied as the `Qr__PublicBaseUrl` environment variable. If the URL ever changes (Wi-Fi/network or port change), update it and regenerate/reprint the cards. User secrets are Development-only and are not committed to Git.
