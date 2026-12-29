"""Validate the files that may be sent to SignPath without requiring credentials."""
from pathlib import Path
import unittest
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parent
NS = '{http://signpath.io/artifact-configuration/v1}'
APPLICATION = {
    'PicoPeg.exe', 'PicoPeg.dll', 'ScreenMark.Core.dll', 'ScreenMark.Studio.dll',
    'ScreenMark.Recording.dll', 'RecordingWorker/ScreenMark.Recording.Worker.exe',
    'Uninstall.exe',
}


class Contract(unittest.TestCase):
    def check_config(self, slug, expected):
        root = ET.parse(ROOT / (slug + '.xml')).getroot()
        self.assertEqual(root.tag, NS + 'artifact-configuration')
        parameter = root.find(f'{NS}parameters/{NS}parameter')
        self.assertEqual(parameter.attrib, {'name': 'version', 'required': 'true'})
        files = root.find(NS + 'zip-file')
        self.assertEqual(len(files), len(expected))
        self.assertEqual({f.get('path') for f in files}, expected)
        for f in files:
            self.assertEqual(f.tag, NS + 'pe-file')
            self.assertEqual(f.get('product-name'), 'PicoPeg')
            self.assertEqual(f.get('product-version'), '$' + '{version}')
            self.assertEqual([node.tag for node in f], [NS + 'authenticode-sign'])

    def test_first_party_only(self):
        self.check_config('windows-app', APPLICATION)

    def test_setup_only(self):
        self.check_config('windows-setup', {'PicoPeg-Setup.exe'})

    def test_no_publish_or_automatic_triggers(self):
        text = (ROOT.parents[1] / '.github/workflows/windows-signing.yml').read_text()
        self.assertIn('workflow_dispatch:', text)
        for forbidden in ('push:', 'schedule:', 'pull_request', 'contents: write', 'gh release'):
            self.assertNotIn(forbidden, text)
        self.assertEqual(text.count('uses: signpath/github-action-submit-signing-request@'), 2)
        self.assertEqual(text.count('wait-for-completion: true'), 2)


if __name__ == '__main__':
    unittest.main()
