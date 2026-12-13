import { Switch } from "@chakra-ui/react";
import { useState } from "react";

// State Names Come From Windows.ApplicationModel.StartupTaskState (Or "Unknown")
const isEnabledState = (state) => state == "Enabled" || state == "EnabledByPolicy";
const isPolicyState = (state) => state == "EnabledByPolicy" || state == "DisabledByPolicy";

export default function AutostartToggle() {

    let [autostartState, setAutostartState] = useState("Unknown");
    let [checkState, setCheckState] = useState("none");

    if (checkState == "none") {
        setCheckState("loading");
        setTimeout(async () => {
            setAutostartState(await igniteView.commandBridge.GetAutostartState());
            setCheckState("success");
        }, 0);
    }

    let setEnabled = async (isChecked) => {
        setCheckState("saving");
        setAutostartState(await igniteView.commandBridge.SetAutostartEnabled(isChecked));
        setCheckState("success");
    };

    let isDisabled = checkState != "success" || autostartState == "Unknown" || isPolicyState(autostartState);

    return (
        <div className="flexy fillx">
            <div className="flexx facenter fillx gap20">
                <label>Autostart On Boot</label>
                <Switch onChange={(e) => setEnabled(e.target.checked)} isChecked={isEnabledState(autostartState)} isDisabled={isDisabled} style={{ marginLeft: "auto" }} size='lg' />
            </div>
            {
                autostartState == "DisabledByUser" &&
                <p style={{ fontSize: "0.8em", opacity: 0.7 }}>Autostart was turned off in Windows. Turn it back on in Windows Settings → Apps → Startup.</p>
            }
            {
                isPolicyState(autostartState) &&
                <p style={{ fontSize: "0.8em", opacity: 0.7 }}>Autostart is managed by your organization.</p>
            }
        </div>
    );
}
