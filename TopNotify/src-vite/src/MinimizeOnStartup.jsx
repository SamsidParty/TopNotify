import { Switch } from "@chakra-ui/react";

export default function MinimizeOnStartup() {


    return (
        <div className="flexx facenter fillx gap20">
            <label>Minimize On Startup</label>
            <Switch onChange={(e) => ChangeSwitch("MinimizeOnStartup", e)} isChecked={Config.MinimizeOnStartup} style={{ marginLeft: "auto" }} size='lg' />
        </div>
    );
}
