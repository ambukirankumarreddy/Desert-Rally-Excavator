# Cabin controls
Choose PC. Register a fictional local profile on first use. F8 saves a screenshot. Alt+F4 exits. Start Training and choose Begin Exercise.

Click in the windscreen to capture the pointer, or hold the right button and move the mouse. Escape releases the cursor or opens Settings. C recentres. Horizontal travel is 135 degrees on each side of forward. W/S raises or lowers the boom, I/K extends or retracts the stick, J/L curls or opens the bucket and A/D swings. Use Space to measure the tooth centre. Retry restores soil, pose and timer.

## Controller connection
For USB HID joysticks and gamepads, centre the physical controls, click Assign next to a joint and move one axis at a time. The device number and axis value identify the binding. Invert reverses it. Bindings are per session.

For serial or network input, open Settings > USB serial / Wi-Fi / Ethernet. Connect only to a trusted device. Serial uses 115200 baud, 8 data bits, no parity, 1 stop bit and LF line endings. Enter the COM number and choose Open serial port. For Wi-Fi or wired Ethernet, set the permitted sender to the controller IPv4 address and click Listen for UDP. Send to the PC IPv4 address on UDP port 45270. Default 127.0.0.1 is local testing only. No broadcast discovery, firewall changes or outgoing hardware commands. IP filtering is not authentication.

Choose USB or UDP separately for each joint. OFF returns that joint to HID. Send four decimal values from -1 through 1 in this order at 20 Hz, one ASCII frame per line or datagram.

    CAB1,0.5,0,-0.25,0

Fields after CAB1 control boom, stick, bucket and swing. Positive means up, extend, open and right respectively. Invalid frames are ignored. After 300 ms without valid data external movement stops. Use all zeroes for neutral. Other device protocols need an adapter.

## Quest Link
The chooser reports whether Unity sees a head-mounted device and running XR display. The PC needs Meta Quest Link and an active Meta OpenXR runtime, and the project needs a Windows XR provider before stereo VR can run. USB presence alone does not enable VR.
